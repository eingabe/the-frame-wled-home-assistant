using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Collections.Generic;

namespace QuietAmbilight
{
    internal static class Lighting
    {
        public static Dictionary<string, string> Command(string key, string value)
        {
            var v = new Dictionary<string, string>(StringComparer.Ordinal);
            if (key == "enabled" || key == "fixed")
            {
                if (value != "ON" && value != "OFF") return null;
                if (key == "fixed" && value == "ON") v["fixedColor"] = "true";
                v["outputEnabled"] = (value == "ON").ToString();
            }
            else if (key == "mode")
            {
                if (value != "TV-Bild" && value != "Feste Farbe") return null;
                v["fixedColor"] = (value == "Feste Farbe").ToString();
            }
            else if (key == "rgb")
            {
                var parts = value.Split(',');
                if (parts.Length != 3 || !byte.TryParse(parts[0], out byte r)
                    || !byte.TryParse(parts[1], out byte g) || !byte.TryParse(parts[2], out byte b)) return null;
                v["red"] = r.ToString(); v["green"] = g.ToString(); v["blue"] = b.ToString();
                v["fixedColor"] = "true";
            }
            else if (int.TryParse(value, out int n))
            {
                if (key == "target_fps" && n >= 10 && n <= 120) v["targetFps"] = n.ToString();
                else if (key == "brightness" && n >= 1 && n <= 100) v[key] = n.ToString();
                else if (key == "smoothing" && n >= 0 && n <= 99) v[key] = n.ToString();
                else return null;
            }
            else return null;
            return v;
        }

        public static void Solid(FrameColors colors, AmbilightConfig config, bool black = false)
        {
            byte r = black ? (byte)0 : (byte)config.Red;
            byte g = black ? (byte)0 : (byte)config.Green;
            byte b = black ? (byte)0 : (byte)config.Blue;
            for (int i = 0; i < colors.Count; i++)
            {
                colors.R[i] = r; colors.G[i] = g; colors.B[i] = b;
            }
        }

        public static void MarkStart(FrameColors colors)
        {
            colors.Clear();
            colors.R[0] = colors.G[0] = colors.B[0] = 100;
            for (int i = 1; i < Math.Min(6, colors.Count); i++) colors.G[i] = 80;
            if (colors.Count > 6) colors.R[colors.Count-1] = 80;
        }

        // Send once when the owner explicitly disables output. A disabled session never
        // sends heartbeats, so the normal WLED controls remain usable.
        public static void SwitchOff(AmbilightConfig config)
        {
            if (!config.TurnOffWled || !IPAddress.TryParse(config.WledIp, out var address)) return;
            try
            {
                using (var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false }))
                using (var body = new StringContent("{\"on\":false,\"tt\":0}", Encoding.UTF8, "application/json"))
                using (var deadline = new CancellationTokenSource(1400))
                using (var result = http.PostAsync("http://" + address + "/json/state", body, deadline.Token).GetAwaiter().GetResult())
                    result.EnsureSuccessStatusCode();
            }
            catch (Exception e) { RuntimeStatus.Error("WLED aus: " + e.GetType().Name); }
        }
    }
}
