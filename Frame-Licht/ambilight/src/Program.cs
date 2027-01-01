using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
#if !HOST_TEST
using Tizen.Applications;
using Tizen.Applications.Messages;
#endif

namespace QuietAmbilight
{
#if !HOST_TEST
    internal sealed class App : ServiceApplication
    {
        const string SettingsAppId = "framelt001.settings";
        const string ReplyPort = "quiet-ambilight-replies";
        Thread _worker;
        MessagePort _settingsPort;

        protected override void OnCreate()
        {
            base.OnCreate();
            try
            {
                _settingsPort = new MessagePort("quiet-ambilight-settings", true);
                _settingsPort.MessageReceived += OnSettingsRequest;
                _settingsPort.Listen();
            }
            catch (Exception e)
            {
                RuntimeStatus.Error("settings message port: " + e.GetType().Name);
            }
            try { Tizen.System.Display.StateChanged += OnDisplayChanged; }
            catch (Exception) { } // TV firmwares differ in display event support.
            _worker = new Thread(AmbilightService.Run) { IsBackground = true, Name = "quiet-ambilight" };
            _worker.Start();
        }

        static void OnDisplayChanged(object sender, Tizen.System.DisplayStateChangedEventArgs args)
        {
            AmbilightService.PanelChanged(args.State == Tizen.System.DisplayState.Off);
        }
        void OnSettingsRequest(object sender, MessageReceivedEventArgs e)
        {
            if (e.Remote.AppId != SettingsAppId || e.Remote.PortName != ReplyPort || !e.Remote.Trusted) return;
            if (!e.Message.TryGetItem("id", out string id) || id.Length > 16 ||
                !e.Message.TryGetItem("method", out string method) ||
                !e.Message.TryGetItem("path", out string path) ||
                !e.Message.TryGetItem("body", out string body)) return;

            var server = AmbilightService.SettingsServer;
            var reply = server == null
                ? (503, "{\"error\":\"Der Dienst wird noch gestartet.\"}")
                : server.Dispatch(method, path, body);
            try
            {
                using (var message = new Bundle())
                {
                    message.AddItem("id", id);
                    message.AddItem("status", reply.Item1.ToString(CultureInfo.InvariantCulture));
                    message.AddItem("body", reply.Item2);
                    _settingsPort.Send(message, SettingsAppId, ReplyPort, true);
                }
            }
            catch (Exception e2) { Console.WriteLine("[quiet-ambilight] settings reply: " + e2.GetType().Name); }
        }

        protected override void OnTerminate()
        {
            try { Tizen.System.Display.StateChanged -= OnDisplayChanged; } catch (Exception) { }
            _settingsPort?.Dispose();
            AmbilightService.Stop();
            if (_worker != null) _worker.Join(3000);
            base.OnTerminate();
        }
        static void Main(string[] args)
        {
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                try { Console.WriteLine("[quiet-ambilight] fatal: " + e.ExceptionObject); } catch { }
                AmbilightService.Stop();
            };
            new App().Run(args);
        }
    }

#endif
    internal static class AmbilightService
    {
        static readonly object ConfigGate = new object();
        static volatile bool _stop;
        static int _configRevision;
        static string _testColor;
        static WledDrgb _wled;
        static ConfigStore _store;
        static AmbilightConfig _currentConfig;
        static volatile HttpControlServer _settingsServer;

        internal static HttpControlServer SettingsServer => _settingsServer;

        public static void Stop()
        {
            _stop = true;
        }
        public static void RequestReload() { Interlocked.Increment(ref _configRevision); }
        public static void RequestTest(string color) { Interlocked.Exchange(ref _testColor, (color ?? "off").ToLowerInvariant()); }
        public static AmbilightConfig ConfigSnapshot() { lock (ConfigGate) return _currentConfig; }

        public static void ApplyMqttCommand(string key, string value)
        {
            if (_store == null) return;
            if (key == "web")
            {
                try
                {
                    if (value == "START" || value == "STOP") _settingsServer?.SetWeb(value == "START");
                }
                catch (Exception e) { RuntimeStatus.Error("Web: "+e.GetType().Name); }
                return;
            }
            if (key == "test")
            {
                if (_store.Load().CanSend && (value == "white" || value == "sides" || value == "start")) RequestTest(value);
                return;
            }
            var v = Lighting.Command(key, value);
            if (v == null) return;
            try
            {
                _store.Update(v, fromMqtt:true);
                RequestReload();
            }
            catch (Exception e) { RuntimeStatus.Error("MQTT setting: " + e.Message); }
        }

        public static void Run()
        {
            HomeAssistantMqtt mqtt = null;
            AmbilightConfig previous = null;
            HttpControlServer http = null;
            try
            {
                string resourcePath, dataPath;
                Paths(out resourcePath, out dataPath);
                NativeVideoCapture.StubDir = Path.GetDirectoryName(resourcePath);
                string settingsKey = File.ReadAllText(Path.Combine(Path.GetDirectoryName(resourcePath), "settings.key")).Trim();
                _store = new ConfigStore(resourcePath, dataPath);
                http = new HttpControlServer(_store, settingsKey, RequestReload, RequestTest);
                http.Start();
                _settingsServer = http;
#if !HOST_TEST
                new Thread(WatchStandby) { IsBackground = true, Name = "panel-state" }.Start();
#endif
                Log("starting Frame Licht 0.3.2; loopback settings API on 127.0.0.1:8798");

                while (!_stop)
                {
                    int revision = Volatile.Read(ref _configRevision);
                    AmbilightConfig config = _store.Load();
                    lock (ConfigGate) _currentConfig = config;
                    if (!config.SameBroker(previous))
                    {
                        mqtt?.Dispose();
                        mqtt = config.CanUseMqtt ? new HomeAssistantMqtt(config, ApplyMqttCommand) : null;
                        mqtt?.Start();
                    }
                    RuntimeStatus.Error("");
                    if (previous != null && previous.CanSend && !config.OutputEnabled)
                        Lighting.SwitchOff(previous);
                    previous = config;
                    RunSession(config, revision);
                }
            }
            catch (Exception e) { Log("service stopped by " + e.GetType().Name + ": " + e.Message); RuntimeStatus.Error(e.Message); }
            finally
            {
                _settingsServer = null;
                mqtt?.Dispose();
                http?.Dispose();
                RuntimeStatus.Session(false, false, false); Log("stopped");
            }
        }

        static readonly object PowerGate = new object();
        static bool _displayOff, _apiStandby;
        internal static void PanelChanged(bool off, bool api = false)
        {
            lock (PowerGate)
            {
                if (api) _apiStandby = off;
                else { _displayOff = off; if (!off) _apiStandby = false; }
                if (_store?.SetSleeping(_displayOff || _apiStandby) == true)
                {
                    Interlocked.Exchange(ref _testColor, null);
                    RequestReload();
                }
            }
        }
        internal static void ResumeAfterPause()
        {
            lock (PowerGate)
            {
                if (_store?.SetSleeping(true) == true) RequestReload();
                _store?.SetSleeping(_displayOff || _apiStandby);
                Interlocked.Exchange(ref _testColor, null);
            }
        }
        internal static bool KeepLastFrame(int rc, double ageMs) => rc == -1 && ageMs < 700;


#if !HOST_TEST
        static void WatchStandby()
        {
            // An optional read of the TV's own local power flag. It never writes to the TV.
            using (var http = new System.Net.Http.HttpClient(new System.Net.Http.HttpClientHandler
                { AllowAutoRedirect = false, UseProxy = false }) { Timeout = TimeSpan.FromSeconds(2) })
            {
                while (!_stop)
                {
                    if (ConfigSnapshot()?.CanSend == true || _apiStandby)
                    {
                        try
                        {
                            string body = http.GetStringAsync("http://127.0.0.1:8001/api/v2/").GetAwaiter().GetResult();
                            PanelChanged(IsStandby(body), api:true);
                        }
                        catch (Exception) { } // Some firmware disallows the local status API.
                    }
                    Thread.Sleep(1500);
                }
            }
        }
#endif
        internal static bool IsStandby(string json)
        {
            using (var doc = System.Text.Json.JsonDocument.Parse(json))
                return doc.RootElement.TryGetProperty("device", out var d) && d.TryGetProperty("PowerState", out var p)
                    && string.Equals(p.GetString(), "standby", StringComparison.OrdinalIgnoreCase);
        }

        static void RunSession(AmbilightConfig config, int revision)
        {
            NativeVideoCapture capture = null;
            try
            {
                var colors = new FrameColors(config.ZoneCount);
                var testColors = new FrameColors(config.ZoneCount);
                var converter = new ColorConverter(config.Hdr, config.HdrReferenceNits);
                var sampler = new ZoneSampler(config.ZoneCount, config.BandPercent,
                    config.LedTop, config.LedRight, config.LedBottom, config.LedLeft, config.FollowMovieEdges);
                var pipeline = new ColorPipeline(config.ZoneCount, config.Smoothing, config.Brightness);
                if (config.HasWledTarget)
                {
                    _wled = new WledDrgb();
                    if (!_wled.Initialize(config.WledIp, config.WledPort, config.LedCount))
                    {
                        RuntimeStatus.Error("WLED: " + _wled.Error);
                        _wled.Dispose(); _wled = null;
                    }
                }
                RuntimeStatus.Session(true, config.OutputEnabled, _wled != null);
                RuntimeStatus.Metrics(!config.OutputEnabled ? "disabled" : config.FixedColor ? "fixed" : "waiting", 0, 0, 0, 0);
                if (config.WantsCapture && _wled != null)
                {
                    capture = new NativeVideoCapture();
                    capture.Initialize(config.CaptureWidth, config.CaptureHeight);
                    Log("video: " + NativeVideoCapture.PreloadStatus);
                }

                int failures = 0, frames = 0;
                long start = Stopwatch.GetTimestamp(), last = start, probe = 0, testUntil = 0;
                double captureMs = 0, sampleMs = 0, sendMs = 0;
                bool first = true;
                DateTime heartbeat = DateTime.UtcNow;
                while (!_stop)
                {
                    DateTime now = DateTime.UtcNow;
                    if (config.CanSend && (now-heartbeat).TotalSeconds > 5) ResumeAfterPause();
                    heartbeat = now;
                    int pending = Volatile.Read(ref _configRevision);
                    if (pending != revision)
                    {
                        AmbilightConfig next = _store.Load();
                        if (!config.CanApplyLive(next)) break;
                        config = next;
                        pipeline.SetTuning(config.Smoothing, config.Brightness);
                        lock (ConfigGate) _currentConfig = config;
                        revision = pending;
                    }
                    string test = Interlocked.Exchange(ref _testColor, null);
                    int seconds = test == "sides" || test == "start" ? 5 : 2;
                    if (config.CanSend && test != null && SendTest(test, testColors, config, seconds))
                        testUntil = Stopwatch.GetTimestamp() + seconds * Stopwatch.Frequency;
                    if (!config.CanSend || _wled == null) { Thread.Sleep(80); continue; }

                    long tick = Stopwatch.GetTimestamp();
                    bool ok = false;
                    if (capture != null && tick >= probe)
                    {
                        NativeFrame frame = new NativeFrame();
                        int rc = capture.Ready ? capture.Capture(out frame) : -1000;
                        captureMs += ElapsedMs(tick);
                        if (rc == 0)
                        {
                            long t = Stopwatch.GetTimestamp();
                            sampler.Sample(frame, config.SampleStride, converter, colors);
                            sampleMs += ElapsedMs(t);
                            RuntimeStatus.MovieInset(sampler.PictureInsetPercent, sampler.PictureSideInsetPercent);
                            if (first)
                            {
                                start = tick; frames = 0;
                                RuntimeStatus.Metrics("video", 0, 0, 0, 0);
                            }
                            failures = 0; last = t; ok = true; first = false; frames++;
                        }
                        else
                        {
                            if (!first && KeepLastFrame(rc, ElapsedMs(last)))
                            {
                                // A busy video plane may return -1 between good frames.
                                // Preserve the rolling FPS window and the last LED colours.
                                Thread.Sleep(18);
                                continue;
                            }
                            first = true;
                            failures++;
                            int wait = rc == -4 ? 1500 : rc == -95 || rc == -2 || rc == -1000 ? 10000 : FailureBackoff(failures);
                            probe = Stopwatch.GetTimestamp() + wait * Stopwatch.Frequency / 1000;
                            RuntimeStatus.Metrics(config.IdleColor ? "fallback" : "waiting", 0, 0, 0, 0);
                            RuntimeStatus.Error(capture.Error ?? ("Bildquelle: " + rc));
                            captureMs = sampleMs = sendMs = 0;
                        }
                    }
                    if (!ok)
                    {
                        Lighting.Solid(colors, config, !config.FixedColor && !config.IdleColor);
                    }
                    pipeline.Apply(colors, preserveDark: !ok);
                    if (tick >= testUntil && Volatile.Read(ref _configRevision) == revision && (DateTime.UtcNow-heartbeat).TotalSeconds <= 5)
                    {
                        long t = Stopwatch.GetTimestamp();
                        if (!_wled.Send(colors, config.EffectiveMapOffset, config.EffectiveMapReverse))
                            RuntimeStatus.Error("WLED: " + _wled.Error);
                        if (ok) sendMs += ElapsedMs(t);
                    }
                    Throttle(tick, ok ? config.TargetFps : Math.Min(20, Math.Max(10, config.TargetFps)));
                    double elapsed = ElapsedMs(start);
                    if (ok && elapsed >= 2500 && frames > 0)
                    {
                        RuntimeStatus.Metrics("video", frames*1000.0/elapsed, captureMs/frames, sampleMs/frames, sendMs/frames);
                        frames = 0; captureMs = sampleMs = sendMs = 0; start = Stopwatch.GetTimestamp();
                    }
                }
            }
            catch (Exception e)
            {
                RuntimeStatus.Error(e.GetType().Name + ": " + e.Message);
                Thread.Sleep(1000);
            }
            finally
            {
                _wled?.Dispose(); _wled = null;
                capture?.Dispose();
                RuntimeStatus.Session(false, config.OutputEnabled, false);
            }
        }

        static bool SendTest(string name, FrameColors colors, AmbilightConfig config, int seconds)
        {
            if (_wled == null) { RuntimeStatus.Error("WLED test: target not configured"); return false; }
            byte level = (byte)Math.Min(90, (255 * config.Brightness + 50) / 100);
            if (name == "start")
            {
                Lighting.MarkStart(colors);
                return _wled.Send(colors, 0, false, (byte)seconds);
            }
            if (name == "sides")
            {
                if (config.SideTotal != colors.Count)
                {
                    RuntimeStatus.Error("WLED test: configure the LED counts per side first");
                    return false;
                }
                colors.PaintSides(config.LedTop, config.LedRight, config.LedBottom, level);
            }
            else
            {
                byte r = 0, g = 0, b = 0;
                if (name == "red") r = level; else if (name == "green") g = level;
                else if (name == "blue") b = level; else if (name == "white") r = g = b = level;
                for (int i = 0; i < colors.Count; i++) { colors.R[i] = r; colors.G[i] = g; colors.B[i] = b; }
            }
            byte timeout = (byte)(seconds + (config.OutputEnabled ? 1 : 0));
            if (_wled.Send(colors, config.EffectiveMapOffset, config.EffectiveMapReverse, timeout)) return true;
            RuntimeStatus.Error("WLED test: " + _wled.Error);
            return false;
        }

        static void Paths(out string resourcePath, out string dataPath)
        {
#if HOST_TEST
            resourcePath = Path.Combine(AppContext.BaseDirectory, "test-fixture", "config.json");
            dataPath = Path.Combine(AppContext.BaseDirectory, "test-fixture", "data", "config.json");
#else
            try
            {
                resourcePath = Path.Combine(Application.Current.DirectoryInfo.Resource, "config.json");
                dataPath = Path.Combine(Application.Current.DirectoryInfo.Data, "config.json");
            }
            catch
            {
                resourcePath = Path.Combine(AppContext.BaseDirectory, "../res/config.json");
                dataPath = Path.Combine(AppContext.BaseDirectory, "config.json");
            }
#endif
        }
        static int FailureBackoff(int n) { return n < 2 ? 100 : n < 5 ? 250 : n < 10 ? 500 : 2000; }
        static void Throttle(long start, int fps)
        {
            if (fps <= 0) return; long target = Stopwatch.Frequency / fps;
            while (true)
            {
                long remaining = target - (Stopwatch.GetTimestamp() - start); if (remaining <= 0) return;
                if (remaining > Stopwatch.Frequency / 500) Thread.Sleep(1); else Thread.Sleep(0);
            }
        }
        static double ElapsedMs(long start) { return (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency; }
        static void Log(string message) { try { Console.WriteLine("[quiet-ambilight] " + message); } catch { } }
    }
}
