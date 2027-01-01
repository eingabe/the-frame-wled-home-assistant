using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using static FrameControl.Engine;
namespace FrameControl {
    internal static class Remote {
        static DateTime lastToggle;
        public static void Check(){
            var client=Engine.Client;
            if(client!=null && Get("mqtt")=="ON") client.Dispatch("status","");
        }
        public static void Send(string action,string value){
            if(!RemoteEnabled)throw new InvalidOperationException("Fernbedienung deaktiviert");
            if(Client==null || Get("mqtt")!="ON")throw new InvalidOperationException("MQTT nicht verbunden");
            Client.Dispatch(action,value);
        }
        public static void Key(string key){ Send("key","KEY_"+key); }
        public static void PowerOff(){ Send("off","OFF"); }
        public static void SetArt(bool flag){
            if(DateTime.UtcNow-lastToggle<TimeSpan.FromSeconds(5))return;
            Panel.ReadForeground();
            if(Get("art")=="")throw new InvalidOperationException("Kunstmodus unbekannt");
            if((Get("art")=="ON")==flag)return;
            lastToggle=DateTime.UtcNow;
            Send("art",flag?"ON":"OFF");
            Thread.Sleep(1250);Panel.Refresh();
        }
    }
}
