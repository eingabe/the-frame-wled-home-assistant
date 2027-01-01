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

namespace FrameControl
{
#if !HOST_TEST
    internal sealed class App : ServiceApplication
    {
        const string SettingsAppId = "framectl01.settings";
        const string ReplyPort = "frame-control-replies";
        Thread _worker;
        MessagePort _settingsPort;

        protected override void OnCreate()
        {
            base.OnCreate();
            try
            {
                _settingsPort = new MessagePort("frame-control-settings", true);
                _settingsPort.MessageReceived += OnSettingsRequest;
                _settingsPort.Listen();
            }
            catch (Exception e)
            {
                Engine.Note("settings message port: " + e.GetType().Name);
            }
            Engine.Init(Application.Current.DirectoryInfo.Resource,Application.Current.DirectoryInfo.Data);
            _worker = new Thread(Engine.Run) { IsBackground = true, Name = "frame-control" };
            _worker.Start();
        }

        void OnSettingsRequest(object sender, MessageReceivedEventArgs e)
        {
            if (e.Remote.AppId != SettingsAppId || e.Remote.PortName != ReplyPort || !e.Remote.Trusted) return;
            if (!e.Message.TryGetItem("id", out string id) || id.Length > 16 ||
                !e.Message.TryGetItem("method", out string method) ||
                !e.Message.TryGetItem("path", out string path) ||
                !e.Message.TryGetItem("body", out string body)) return;

            Engine.State["lastMenuRequest"]=DateTime.UtcNow.ToString("o");
            var server = Engine.SettingsServer;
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
            catch (Exception e2) { Console.WriteLine("[frame-control] settings reply: " + e2.GetType().Name); }
        }

        protected override void OnTerminate()
        {
            _settingsPort?.Dispose();
            Engine.Stop();
            if (_worker != null) _worker.Join(3000);
            base.OnTerminate();
        }
        static void Main(string[] args)
        {
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                try { Console.WriteLine("[frame-control] fatal: " + e.ExceptionObject); } catch { }
                Engine.Stop();
            };
            new App().Run(args);
        }
    }

#endif
}
