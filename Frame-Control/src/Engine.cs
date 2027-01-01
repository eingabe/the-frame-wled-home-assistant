using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Linq;
using System.Globalization;
using System.Text.RegularExpressions;

namespace FrameControl {
    internal sealed class Config {
        public string MqttHost {get;set;}="192.0.2.30";
        public int MqttPort {get;set;}=1883;
        public string MqttUsername {get;set;}="";
        public string MqttPassword {get;set;}="";
        public string MqttBaseTopic {get;set;}="frame_control_65";
        public string MqttClientId {get;set;}="frame_control_65";
        public bool MqttTls {get;set;}
        public bool CanUseMqtt {get;set;}
        public bool Remote {get;set;}
    }

    internal static class Engine {
        public static string Data;
        static string resource;
        static volatile bool done;
        static readonly object gate=new object();
        static Config config;
        static int revision;
        public static volatile HttpControlServer SettingsServer;
        public static readonly ConcurrentDictionary<string,string> State=new ConcurrentDictionary<string,string>();
        static readonly BlockingCollection<(string,string,DateTime)> commands=new BlockingCollection<(string,string,DateTime)>(24);
        public static bool Stopping=>done;
        public static bool RemoteEnabled=>config!=null && config.Remote;
        public static void Init(string res,string data){resource=res;Data=data;}
        public static void Stop(){done=true;}
        public static volatile HomeAssistantMqtt Client;
        public static void Mqtt(bool on){State["mqtt"]=on?"ON":"OFF";if(on && Get("note").StartsWith("MQTT:"))Note("");}
        public static string Get(string k)=>State.TryGetValue(k,out var v)?v:"";
        public static void Note(string s){State["note"]=s;}
        static string file=>Path.Combine(Data,"settings.json");
        static void Save(Config c) {
            File.WriteAllText(file+".tmp",JsonSerializer.Serialize(c),new UTF8Encoding(false));
            File.Move(file+".tmp",file,true);
            config=c;Interlocked.Increment(ref revision);
        }
        public static string Dispatch(string path,string body){
            lock(gate) {
                if(path=="GET /api/status")return JsonSerializer.Serialize(State.ToDictionary(x=>x.Key,x=>x.Value));
                if(path=="GET /api/config") return JsonSerializer.Serialize(new{config.MqttHost,config.MqttPort,config.MqttUsername,config.MqttTls,config.MqttBaseTopic,config.MqttClientId,config.Remote,config.CanUseMqtt,PasswordSet=config.MqttPassword.Length>0});
                if(path=="POST /api/check"){Remote.Check();Panel.Refresh();return "{}";}
                if(path=="POST /api/config"){
                    var c=JsonSerializer.Deserialize<Config>(body);
                    if(c==null || string.IsNullOrWhiteSpace(c.MqttHost)||Uri.CheckHostName(c.MqttHost)==UriHostNameType.Unknown||
                       c.MqttPort<=0||c.MqttPort>65535|| !Regex.IsMatch(c.MqttBaseTopic??"",@"^[A-Za-z0-9_-]+(/[A-Za-z0-9_-]+)*$")||
                       !Regex.IsMatch(c.MqttClientId??"",@"^[A-Za-z0-9_-]{1,60}$")||c.MqttClientId=="frame_licht_65"||c.MqttBaseTopic=="frame_licht_65")
                        throw new ArgumentException("Broker, Port, Client-ID und Topic prüfen.");
                    if(string.IsNullOrEmpty(c.MqttPassword)){
                        if(config.MqttPassword.Length>0&&(c.MqttHost!=config.MqttHost || c.MqttPort!=config.MqttPort||c.MqttTls!=config.MqttTls))
                            throw new ArgumentException("Beim Brokerwechsel Passwort erneut eingeben.");
                        c.MqttPassword=config.MqttPassword;
                    }
                    Save(c);
                    if(!c.Remote)State["remote"]="OFF";
                    return "{}";
                }
                throw new ArgumentException("Unbekannte Aktion.");
            }
        }
        public static void Run(){
            HomeAssistantMqtt client=null;
            try {
                config=File.Exists(file)?JsonSerializer.Deserialize<Config>(File.ReadAllText(file)):new Config();
                // Remove the obsolete pairing credential from the earlier test build.
                string legacy=Path.Combine(Data,"remote.token");
                if(File.Exists(legacy))File.Delete(legacy);
                var srv=new HttpControlServer(File.ReadAllText(Path.Combine(resource,"settings.key")).Trim());
                srv.Start();SettingsServer=srv;
                StartWorker(Work);StartWorker(Panel.Poll);
                int active=-1;
                while(!done){
                    if(active!=Volatile.Read(ref revision)){
                        client?.Dispose();
                        lock(gate){
                            active=revision;
                            client=Client=new HomeAssistantMqtt(config,Receive);client.Start();
                        }
                    }
                    Thread.Sleep(180);
                }
            }catch(Exception e){Note("Start: "+e.GetType().Name);}
            finally{done=true;client?.Dispose();SettingsServer?.Dispose();}
        }
        static void StartWorker(ThreadStart fn){
            new Thread(()=>{while(!done){try{fn();}catch(Exception e){Note(e.GetType().Name);Thread.Sleep(2500);}}}){IsBackground=true}.Start();
        }
        static DateTime telemetryUntil;
        static void Receive(string key,string value){
            if(value.Length>1200 || value.Length==0)return;
            if(key=="receipt"){
                if(value=="OK"){State["ack"]=DateTime.UtcNow.ToString("o");Note("");Panel.Refresh();}
                return;
            }
            if(key=="programme"){
                try {
                    var fields=JsonSerializer.Deserialize<Dictionary<string,string>>(value);
                    if(fields==null)return;
                    lock(gate){
                        State["remote"]=RemoteEnabled && fields.TryGetValue("ready",out var ready) && ready=="ON"?"ON":"OFF";
                        State["connection"]=!RemoteEnabled?"Aus":Get("remote")=="ON"?"Home Assistant verbunden":"HA-Fernbedienung offline";
                        foreach(string field in new[]{"channel","station","show","ha_input"})
                            State[field=="ha_input"?field:"ha_"+field]=fields.TryGetValue(field,out var v)&&v!=null&&v.Length<240&&v!="unavailable"&&v!="unknown"&&v!="None"?v.Trim():"";
                        State["reported_foreground"]=Get("foreground");
                        telemetryUntil=DateTime.UtcNow.AddSeconds(90);
                        UpdateProgramme();
                    }
                }catch(Exception){Note("Programmdaten ungültig");}
                return;
            }
            if(value.Length<=95)commands.TryAdd((key,value,DateTime.UtcNow));
        }
        // Never derive a station from a command, channel number or an app label.
        public static void UpdateProgramme(){
            lock(gate){
                bool active=Get("power")=="on" && Get("art")=="OFF";
                bool fresh=active && DateTime.UtcNow<=telemetryUntil && Get("foreground")==Get("reported_foreground");
                bool live=fresh && !Catalog.Apps.ContainsKey(Get("app"));
                State["station"]=live?Get("ha_station"):"";
                State["channel"]=live?Get("ha_channel"):"";
                State["show"]=active && Get("local_title")!=""?Get("local_title"):fresh?Get("ha_show"):"";
            }
        }
        public static void Expire(){
            lock(gate)if(DateTime.UtcNow>telemetryUntil){
                foreach(string k in new[]{"ha_channel","ha_station","ha_show","ha_input"})State[k]="";
                State["remote"]="OFF"; State["connection"]=RemoteEnabled?"Warte auf Home Assistant":"Aus";
            }
        }
        static void Work(){
            while(!done){
                if(!commands.TryTake(out var m,500))continue;
                if((DateTime.UtcNow-m.Item3).TotalSeconds>5) continue;
                try{
                    Note(""); Execute(m.Item1,m.Item2);
                }catch(Exception e){Note(e is ArgumentException || e is InvalidOperationException?e.Message.Substring(0,Math.Min(125,e.Message.Length)):e.GetType().Name);}
            }
        }
        public static readonly Dictionary<string,string> Keys=new Dictionary<string,string>{
            {"HOME","Home"},{"RETURN","Zurück"},{"UP","Hoch"},{"DOWN","Runter"},{"LEFT","Links"},{"RIGHT","Rechts"},{"ENTER","OK"},
            {"EXIT","Beenden"},{"MENU","Menü"},{"SOURCE","Eingänge"},{"GUIDE","Programmführer"},{"INFO","Info"},
            {"CHUP","Sender vor"},{"CHDOWN","Sender zurück"},{"PRECH","Letzter Sender"},{"CH_LIST","Senderliste"},
            {"VOLUP","Lauter"},{"VOLDOWN","Leiser"},{"PLAY","Wiedergabe"},{"PAUSE","Pause"},{"STOP","Stopp"},
            {"REWIND","Zurückspulen"},{"FF","Vorspulen"},{"RED","Rot"},{"GREEN","Grün"},{"YELLOW","Gelb"},{"BLUE","Blau"}
        };
        public static readonly string[] Inputs={"TV","HDMI 1","HDMI 2","HDMI 3","HDMI 4"};
        public static void Execute(string key,string value){
            if(!RemoteEnabled && key!="refresh")throw new InvalidOperationException("Fernbedienung deaktiviert");
            switch(key){
            case "key":
                if(!Keys.ContainsKey(value)&&!Regex.IsMatch(value,"^[0-9]$"))return;
                Remote.Key(value);break;
            case "input":
                int index=Array.IndexOf(Inputs,value);if(index<0)return;
                Remote.Key(index==0?"TV":"HDMI"+index); State["input_request"]=value;break;
            case "channel":
                if(!Regex.IsMatch(value,"^[0-9]{1,4}$") || int.Parse(value)==0)return;
                Remote.Send("channel",value);State["requested"]=value;break;
            case "app":
                if(!Catalog.Apps.ContainsKey(value))return;
                Panel.Launch(value);State["app_request"]=value;break;
            case "volume":
                if(!int.TryParse(value,out int nVol)||nVol<0||nVol>100)return;
                Panel.Set("Volume",nVol);break;
            case "mute":
                if(value!="OFF"&&value!="ON")return;
                Panel.Set("Mute",value=="ON"?1:0);break;
            case "art":
                if(value!="OFF"&&value!="ON")return;
                Remote.SetArt(value=="ON");break;
            case "off":
                if(value!="OFF")return;
                Remote.PowerOff();break;
            case "refresh":
                if(value=="READ"){Panel.Refresh();Remote.Check();}break;
            }
        }
    }
}
