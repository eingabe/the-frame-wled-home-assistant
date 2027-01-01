using System.Reflection;
using System.Text.Json;
using static FrameControl.Engine;
namespace FrameControl;

// No TV, network, files or personal credentials required.
static class Panel {
    public static void Poll(){}
    public static void Set(string key,int value)=>throw new Exception("Unwanted change");
    public static void ReadForeground(){}
    public static void Refresh(){}
    public static void Launch(string name)=>throw new Exception("Unwanted launch");
}
static class Regression {
    static int checks;
    static BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Static;
    static void Check(bool ok,string name){
        if(!ok)throw new Exception(name);
        checks++;Console.WriteLine("PASS "+name);
    }
    static void Report(string station="",string channel="",string show=""){
        typeof(Engine).GetMethod("Receive",flags).Invoke(null,new object[]{"programme",
            JsonSerializer.Serialize(new{station,channel,show,ready="ON"})});
    }
    static void Main(){
        State["foreground"]="org.tizen.hbbtv";
        State["app"]="HbbTV";State["power"]="on";State["art"]="OFF";
        State["requested"]="42";
        Report();
        Check(Get("station")==""&&Get("show")==""&&Get("channel")==""&&Get("requested")=="42","Never infer a station from HbbTV or a button");
        Report("Sender im Test","12","Nachrichten im Test");
        Check(Get("station")=="Sender im Test"&&Get("channel")=="12"&&Get("requested")=="42","Use the reported station and number");
        Check(Get("show")=="Nachrichten im Test","Reported title");
        State["local_title"]="Testvideo";UpdateProgramme();
        Check(Get("show")=="Testvideo","Foreground title");
        State["local_title"]="";State["art"]="ON";UpdateProgramme();
        Check(Get("station")==""&&Get("show")==""&&Get("channel")=="","Art clears TV data");
        State["art"]="OFF";State["foreground"]="framectl01.settings";State["app"]="Frame Control";UpdateProgramme();
        Check(Get("station")==""&&Get("show")=="","Changing apps clears stale feedback");
        Report("Restwert","4");
        Check(Get("station")==""&&Get("channel")=="","No tuner station on the settings page");
        State["app"]="HbbTV";State["foreground"]="org.tizen.hbbtv";
        Report("unknown","unavailable","None");
        Check(Get("station")==""&&Get("show")==""&&Get("channel")=="","Missing fields");
        Report("","7","");
        Check(Get("station")==""&&Get("channel")=="7","No station mapping based on channel number");
        Report("Test","1","Sendung");
        typeof(Engine).GetField("telemetryUntil",flags).SetValue(null,DateTime.UtcNow.AddSeconds(-1));
        Expire();UpdateProgramme();
        Check(Get("station")==""&&Get("channel")==""&&Get("show")=="","Expired data");
        bool blocked=false;
        try{Execute("key","HOME");}catch(InvalidOperationException e){blocked=e.Message=="Fernbedienung deaktiviert";}
        Check(blocked,"Controls disabled by default");
        typeof(Engine).GetField("config",flags).SetValue(null,new Config{Remote=true,MqttPassword="dummy-credential"});
        Check(!Dispatch("GET /api/config","").Contains("dummy-credential"),"MQTT password omitted");
        Execute("channel","-1");Execute("channel","0");Execute("channel","12345");Execute("channel","1A");Execute("app","unlisted");
        Execute("key","POWER");Execute("volume","102");Execute("mute","invalid");Execute("input","HDMI 9");
        Check(Get("requested")=="42","Invalid commands ignored");
        Console.WriteLine(checks+" checks passed");
    }
}
