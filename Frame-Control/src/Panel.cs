using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using System.Linq;
using System.Threading;
using Tizen.Applications;
using Tizen.Multimedia.Remoting;
using static FrameControl.Engine;
namespace FrameControl {
    internal static class Panel {
        static readonly HttpClient client=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false}){Timeout=TimeSpan.FromMilliseconds(1900)};
        static readonly AutoResetEvent refresh=new AutoResetEvent(false);
        public static void Refresh()=>refresh.Set();
        static string local="127.0.0.1";
        static string dmr="192.0.2.10";
        const string ip="192.0.2.10";
        static string Device(string host){
            var text=client.GetStringAsync("http://"+host+":8001/api/v2/").GetAwaiter().GetResult();
            using(var doc=JsonDocument.Parse(text)){
                var dev=doc.RootElement.GetProperty("device");
                if(dev.GetProperty("modelName").GetString()!="GQ65LS03AAUXZG")throw new InvalidOperationException("TV-Modell prüfen");
                return dev.GetProperty("PowerState").GetString();
            }
        }
        static XDocument Soap(string service,string method,string arguments){
            string ns="urn:schemas-upnp-org:service:"+service+":1";
            string body="<s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\"><s:Body><u:"+method+" xmlns:u=\""+ns+"\"><InstanceID>0</InstanceID>"+arguments+"</u:"+method+"></s:Body></s:Envelope>";
            var uri="http://"+dmr+":9197/upnp/control/"+service+"1";
            using(var req=new HttpRequestMessage(HttpMethod.Post,uri)){
                req.Headers.TryAddWithoutValidation("SOAPACTION","\""+ns+"#"+method+"\"");
                req.Content=new StringContent(body,Encoding.UTF8,"text/xml");
                using(var reply=client.SendAsync(req).GetAwaiter().GetResult()){
                    reply.EnsureSuccessStatusCode();
                    return XDocument.Parse(reply.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                }
            }
        }
        static string Read(string feature){
            var doc=Soap("RenderingControl","Get"+feature,"<Channel>Master</Channel>");
            return doc.Descendants().First(x=>x.Name.LocalName=="Current"+feature).Value;
        }
        public static void Set(string feature,int value){
            if(feature!="Mute"&&feature!="Volume")return;
            string prop="Desired"+feature;
            Soap("RenderingControl","Set"+feature,"<Channel>Master</Channel><"+prop+">"+value+"</"+prop+">");
            Refresh();
        }
        public static void Launch(string name){
            var ids=Catalog.Apps[name];
            try {
                var req=new AppControl{ApplicationId=ids[1],Operation=AppControlOperations.Default};
                AppControl.SendLaunchRequest(req);
                State["launchMethod"]="Tizen";
            } catch(Exception ex){
                State["launchMethod"]=ex.GetType().Name;
                try{
                    using(var result=client.PostAsync("http://"+ip+":8001/api/v2/applications/"+Uri.EscapeDataString(ids[0]),new StringContent("")).GetAwaiter().GetResult()){
                        State["launchMethod"]+=" / HTTP "+(int)result.StatusCode;
                        result.EnsureSuccessStatusCode();
                    }
                }catch(Exception){throw new InvalidOperationException("App-Start vom Fernseher abgelehnt");}
            }
        }
        public static void ReadForeground(){
            var running=ApplicationManager.GetRunningApplicationsAsync().GetAwaiter().GetResult();
            string active="",raw="";
            foreach(var ctx in running){
                if(ctx.State!=ApplicationRunningContext.AppState.Foreground)continue;
                var entry=Catalog.Apps.FirstOrDefault(x=>x.Value[1]==ctx.ApplicationId||x.Value[0]==ctx.ApplicationId);
                raw=ctx.ApplicationId;
                if(entry.Key!=null){active=entry.Key;break;}
                try{active=ApplicationManager.GetInstalledApplication(raw).Label;}catch(Exception){}
            }
            if(raw=="org.tizen.hbbtv")active="HbbTV";
            if(raw=="org.tizen.art-app")active="Kunstmodus";
            if(raw!="com.samsung.tv.notification-app")
                State["art"]=raw=="org.tizen.art-app"?"ON":raw==""?"":"OFF";
            State["app"]=active??"";State["foreground"]=raw;
        }
        static void ReadTransport(){
            var pos=Soap("AVTransport","GetPositionInfo","");
            var meta=pos.Descendants().FirstOrDefault(n=>n.Name.LocalName=="TrackMetaData")?.Value;
            State["dlna"]="";
            if(string.IsNullOrEmpty(meta)||!meta.StartsWith("<")||meta.Length>64000)return;
            var xml=XDocument.Parse(meta);
            var title=xml.Descendants().FirstOrDefault(n=>n.Name.LocalName=="title")?.Value??"";
            if(title.Length<180)State["dlna"]=title;
        }
        static MediaControllerManager media;
        static DateTime retryMedia;
        static void Metadata(){
            // Only treat metadata of the active foreground player as current.
            string title="",active=Get("foreground");
            if(DateTime.UtcNow<retryMedia)return;
            try{
                if(media==null)media=new MediaControllerManager();
                var controllers=media.GetActiveControllers();
                int count=0;
                foreach(var c in controllers){
                    count++;
                    if(c.ServerAppId!=active || Get("art")=="ON")continue;
                    var m=c.GetMetadata();
                    if(m!=null && !string.IsNullOrWhiteSpace(m.Title) && m.Title.Length<235)title=m.Title.Trim();
                }
                State["media"]=count.ToString();
            }catch(Exception e){
                State["media"]=e.GetType().Name;retryMedia=DateTime.UtcNow.AddMinutes(2);
                try{media?.Dispose();}catch{} media=null;
            }
            State["local_title"]=title;
        }
        public static void Poll(){
            int tick=0;
            while(!Stopping){
                try{State["power"]=Device(local);State["api"]=local;}
                catch(Exception e){State["api"]=e.GetType().Name;State["power"]="";local=local==ip?"127.0.0.1":ip;}
                try{
                    State["volume"]=Read("Volume");string m=Read("Mute");
                    State["mute"]=m=="1"||m=="true"?"ON":"OFF";State["sound"]=dmr;
                }catch(Exception e){State["mute"]="";State["volume"]="";State["sound"]=e.GetType().Name;dmr=dmr==ip?"127.0.0.1":ip;}
                try {ReadForeground();}
                catch(Exception e){State["foreground"]=e.GetType().Name;State["app"]="";State["art"]="";}
                Metadata();
                if(++tick%5==1)try{ReadTransport();}catch(Exception){State["dlna"]="";}
                if(Get("art")=="ON") State["app"]="Kunstmodus";
                Expire();
                UpdateProgramme();
                State["input"]=Get("ha_input");
                if(Get("art")=="ON")State["input"]="Kunstmodus";
                if(Get("input")=="" && Get("foreground")=="org.tizen.hbbtv")State["input"]="TV · HbbTV";
                if(Get("input")=="" && Catalog.Apps.ContainsKey(Get("app")))State["input"]="App · "+Get("app");
                refresh.WaitOne(2300);
            }
        }
    }
}
