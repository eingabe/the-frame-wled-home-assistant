using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace FrameControl
{
    internal sealed class HttpControlServer : IDisposable
    {
        volatile bool _stop;
        TcpListener _listener;
        Thread _thread;
        readonly byte[] _key;
        public HttpControlServer(string key)
        {
            if (key.Length!=64) throw new ArgumentException();
            _key=Encoding.ASCII.GetBytes(key);
        }
        const int Port=8808;
        public void Start()
        {
            _listener = new TcpListener(IPAddress.Loopback, Port);
            _listener.Start(4);
            _thread = new Thread(Run) { IsBackground = true, Name = "ambilight-http" };
            _thread.Start();
        }

        void Run()
        {
            while (!_stop)
            {
                TcpClient client = null;
                try
                {
                    if (!_listener.Pending()) { Thread.Sleep(35); continue; }
                    client = _listener.AcceptTcpClient(); Handle(client);
                }
                catch (SocketException) { if (!_stop) Engine.Note("settings listener socket error"); }
                catch (Exception e) { if (!_stop) Engine.Note("settings API: " + e.Message); }
                finally { if (client != null) client.Dispose(); }
            }
        }

        void Handle(TcpClient client)
        {
            client.ReceiveTimeout = 3000; client.SendTimeout = 3000;
            using (NetworkStream stream = client.GetStream())
            {
                string headers = ReadHeaders(stream);
                string[] lines = headers.Split(new[] { "\r\n" }, StringSplitOptions.None);
                if (lines.Length == 0 || String.IsNullOrEmpty(lines[0])) return;
                string[] first = lines[0].Split(' ');
                if (first.Length < 2) { ReplyJson(stream, 400, "{\"error\":\"bad request\"}"); return; }
                string method = first[0]; string path = first[1].Split('?')[0];
                int contentLength = 0;
                string suppliedKey = "";
                for (int i = 1; i < lines.Length; i++)
                {
                    string line = lines[i];
                    int colon = line.IndexOf(':');
                    if (colon <= 0) continue;
                    string name = line.Substring(0, colon).Trim();
                    string value = line.Substring(colon + 1).Trim();
                    if (name.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
                        Int32.TryParse(value, out contentLength);
                    if (name.Equals("X-Frame-Control-Key", StringComparison.OrdinalIgnoreCase))
                        suppliedKey = value;
                }
                if (!ValidSettingsKey(suppliedKey)) { ReplyJson(stream,403,"{}");return; }
                if(contentLength<0 || contentLength>8192) {ReplyJson(stream,400,"{}");return;}
                var result=Dispatch(method,path,Encoding.UTF8.GetString(ReadExact(stream,contentLength)));
                ReplyJson(stream,result.Status,result.Body);
            }
        }
        public (int Status,string Body) Dispatch(string method,string path,string body)
        {
            try { return (200,Engine.Dispatch(method+" "+path,body)); }
            catch (Exception e) {return (400,System.Text.Json.JsonSerializer.Serialize(new {error=e is ArgumentException ? e.Message : e.GetType().Name}));}
        }
        bool ValidSettingsKey(string supplied)
        {
            return CryptographicOperations.FixedTimeEquals(_key, Encoding.ASCII.GetBytes(supplied));
        }

        static string ReadHeaders(Stream stream)
        {
            var data = new MemoryStream(); int state = 0;
            while (data.Length < 16384)
            {
                int value = stream.ReadByte(); if (value < 0) throw new EndOfStreamException();
                data.WriteByte((byte)value);
                state = state == 0 && value == 13 ? 1 : state == 1 && value == 10 ? 2 :
                        state == 2 && value == 13 ? 3 : state == 3 && value == 10 ? 4 : 0;
                if (state == 4) return Encoding.ASCII.GetString(data.ToArray());
            }
            throw new InvalidDataException("headers too large");
        }

        static byte[] ReadExact(Stream stream, int count)
        {
            var data = new byte[count]; int read = 0;
            while (read < count)
            {
                int n = stream.Read(data, read, count - read); if (n <= 0) throw new EndOfStreamException(); read += n;
            }
            return data;
        }

        static void ReplyJson(Stream stream, int status, string body)
        { Reply(stream, status, body, "application/json; charset=utf-8"); }

        static void Reply(Stream stream, int status, string body, string contentType)
        {
            byte[] payload = Encoding.UTF8.GetBytes(body ?? "");
            string reason = status == 200 ? "OK" : status == 204 ? "No Content" :
                status == 403 ? "Forbidden" : status == 404 ? "Not Found" :
                status == 500 ? "Internal Server Error" : "Bad Request";
            string header = "HTTP/1.1 " + status + " " + reason + "\r\n" +
                "Content-Type: " + contentType + "\r\n" +
                "Content-Length: " + payload.Length + "\r\n" +
                "X-Frame-Options: DENY\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\n" +
                "Cache-Control: no-store\r\nConnection: close\r\n\r\n";
            byte[] h = Encoding.ASCII.GetBytes(header); stream.Write(h, 0, h.Length);
            if (payload.Length > 0) stream.Write(payload, 0, payload.Length);
        }

        public void Dispose()
        {
            _stop = true;
            try { if (_listener != null) _listener.Stop(); } catch { }
            if (_thread != null && Thread.CurrentThread != _thread) _thread.Join(1000);
        }
    }
}
