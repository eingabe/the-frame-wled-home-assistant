using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using QuietAmbilight;

internal static partial class TestMain
{
    static void FrameTests()
    {
        Run("standby detection only on explicit panel state", () => {
            Equal(false,AmbilightService.IsStandby("{}"));
            Equal(false,AmbilightService.IsStandby("{\"device\":{\"PowerState\":\"on\"}}"));
            Equal(true,AmbilightService.IsStandby("{\"device\":{\"PowerState\":\"standby\"}}"));
        });
        Run("cold start ignores legacy ON, MQTT only, settings preserved", PowerSession);
        Run("brief gaps preserve the frame and FPS, long gaps fall back", () => {
            Equal(true,AmbilightService.KeepLastFrame(-1,180));
            Equal(false,AmbilightService.KeepLastFrame(-1,701));
            Equal(false,AmbilightService.KeepLastFrame(-4,50));
        });
        Run("four corners x two directions x every shift, asymmetric sides", CornerMapping);
        Run("first marker and end marker start at physical stream zero", MarkerTest);
        Run("MQTT command parsing, limits, RGB order and TV mode", CommandHandling);
        Run("300 LEDs in one 902 byte DRGB frame with correct sides", Frame300);
        Run("hard, soft and low-level fixed colors", Transitions);
        Run("reject broken geometry before overwriting configuration", RejectBadLayout);
        Run("service / MQTT Discovery / commands / UDP / unavailable capture / off", Integration);
    }

    static void PowerSession()
    {
        string path=Path.GetTempFileName();
        try
        {
            var c=new AmbilightConfig{ WledIp="127.0.0.1",LedCount=23,OutputEnabled=true,
                MqttEnabled=true,MqttHost="localhost",Brightness=44, MqttPassword="fixture" };
            File.WriteAllText(path,c.ToJson(true));
            var store=new ConfigStore(path,path);
            Equal(false,store.Load().OutputEnabled);
            Equal(false,store.Update(Lighting.Command("rgb","14,25,32"),true).OutputEnabled);
            bool error=false;
            try {store.Update(Lighting.Command("enabled","ON"));}
            catch(ArgumentException){error=true;}
            Equal(true,error);
            Equal(true,store.Update(Lighting.Command("fixed","ON"),true).OutputEnabled);
            Equal(true,store.Update(Lighting.Command("smoothing","31")).OutputEnabled);
            Equal(false,AmbilightConfig.Load(path).OutputEnabled);
            var next=new ConfigStore(path,path).Load();
            Equal(false,next.OutputEnabled); Equal(true,next.FixedColor); Equal("14,25,32",next.Rgb);
            Equal(31,next.Smoothing); Equal("fixture",next.MqttPassword);
            Equal(true,store.SetSleeping(true));
            error=false;
            try{store.Update(Lighting.Command("enabled","ON"),true);}catch(ArgumentException){error=true;}
            Equal(true,error); store.SetSleeping(false);
            Equal(false,store.Load().OutputEnabled);
            Equal(true,store.Update(Lighting.Command("enabled","ON"),true).OutputEnabled);
            Equal(false,store.Update(new Dictionary<string,string>{{"mqttEnabled","false"}}).OutputEnabled);
        }
        finally { File.Delete(path); }
    }

    static void CornerMapping()
    {
        var c = new AmbilightConfig { LedTop = 6, LedRight = 2, LedBottom = 5, LedLeft = 4 };
        int[] first = {0, 6, 8, 13}, reverse = {16, 5, 7, 12};
        var f = new FrameColors(c.SideTotal);
        for (int i=0; i<f.Count; i++) f.R[i]=(byte)i;
        for (int corner=0; corner<4; corner++)
        foreach (bool cw in new bool[]{false,true})
        for (int move=0; move<f.Count; move++)
        {
            c.StartCorner=corner; c.Clockwise=cw; c.MapOffset=move;
            byte[] data = WledDrgb.BuildPacketForTest(f, f.Count, c.EffectiveMapOffset, c.EffectiveMapReverse);
            int i0 = cw ? first[corner] : reverse[corner];
            for(int n=0;n<f.Count;n++)
                Equal((byte)((i0 + (cw ? n+move : -n-move) + 2*f.Count)%f.Count), data[2+3*n]);
        }
    }

    static void MarkerTest()
    {
        var f = new FrameColors(300);
        Lighting.MarkStart(f);
        Equal((byte)100,f.B[0]); Equal((byte)80,f.G[5]); Equal((byte)0,f.G[6]);
        Equal((byte)80,f.R[299]); Equal((byte)0,f.G[299]);
    }
    static void CommandHandling()
    {
        var c = new AmbilightConfig {WledIp="127.0.0.1",LedCount=300};
        c.Apply(Lighting.Command("enabled","ON"),true); Equal(true,c.WantsCapture);
        c.Apply(Lighting.Command("rgb","0,123,255"),true); Equal(false,c.WantsCapture);
        Equal("0,123,255",c.Rgb); Equal(true,c.FixedColor);
        c.Apply(Lighting.Command("mode","TV-Bild"),true); Equal(true,c.WantsCapture);
        c.Apply(Lighting.Command("enabled","OFF"),true); Equal(false,c.CanSend);
        Equal(true,Lighting.Command("rgb","0,256,1")==null);
        Equal(true,Lighting.Command("smoothing","100")==null);
        Equal(true,Lighting.Command("enabled","broken")==null);
        Equal(true,Lighting.Command("mqttPassword","test")==null);
        c.Apply(Lighting.Command("fixed","ON"),true); Equal(true,c.FixedColor);
        Equal(true,c.OutputEnabled); Equal(false,c.WantsCapture);
    }
    static void Frame300()
    {
        var f = new FrameColors(300);
        f.PaintSides(96,54,96,55);
        var b=WledDrgb.BuildPacketForTest(f,300,0,false);
        Equal(902,b.Length); Equal((byte)2,b[0]);
        for(int i=0;i<300;i++)
        {
            Equal((byte)(i<96 || i>=246 ?55:0),b[2+3*i]);
            Equal((byte)((i>=96 && i<150)||i>=246?55:0),b[3+3*i]);
            Equal((byte)(i>=150 && i<246?55:0),b[4+3*i]);
        }
    }
    static void Transitions()
    {
        var p=new ColorPipeline(1,70,100);
        var f=new FrameColors(1);
        p.Apply(f); f.R[0]=200; p.Apply(f); Equal((byte)60,f.R[0]);
        p.SetTuning(0,100); f.R[0]=200; p.Apply(f); Equal((byte)200,f.R[0]);
        f.R[0]=3; p.Apply(f,preserveDark:true); Equal((byte)3,f.R[0]);
    }

    static void RejectBadLayout()
    {
        string path=Path.GetTempFileName();
        try
        {
            File.WriteAllText(path,"{\"ledTop\":90,\"ledLeft\":24}");
            var store=new ConfigStore(path,path);
            bool error=false;
            try {store.Update(new Dictionary<string,string>{{"ledLeft","450"}});}
            catch(ArgumentException){error=true;}
            Equal(true,error); Equal(114,store.Load().SideTotal);
            store.Update(new Dictionary<string,string>{{"mqttPassword","fixture"},{"mqttHost","local.test"}});
            error=false;
            try {store.Update(new Dictionary<string,string>{{"mqttHost","other.test"}});}
            catch(ArgumentException){error=true;}
            Equal(true,error); Equal("local.test",store.Load().MqttHost);
        }
        finally { File.Delete(path); }
    }

    static byte[] Packet(Stream s, out int head)
    {
        head=s.ReadByte(); if(head<0) throw new EndOfStreamException();
        int n=0, factor=1, b;
        do { b=s.ReadByte(); if (b<0) throw new EndOfStreamException(); n+=(b&127)*factor; factor*=128; } while(b>=128);
        var data=new byte[n]; s.ReadExactly(data); return data;
    }
    static void Send(Stream s,string key,string text, bool retained=false)
    {
        byte[] address=Encoding.UTF8.GetBytes("testing/set/"+key), data=Encoding.UTF8.GetBytes(text);
        s.WriteByte((byte)(retained?49:48)); s.WriteByte((byte)(2+address.Length+data.Length));
        s.WriteByte(0);s.WriteByte((byte)address.Length);s.Write(address);s.Write(data);
    }
    static void WaitFor(Func<bool> ready)
    {
        if(!SpinWait.SpinUntil(ready,4500))throw new Exception("timed out waiting for state");
    }
    static void Integration()
    {
        string root=Path.Combine(AppContext.BaseDirectory,"test-fixture");
        if(Directory.Exists(root))throw new Exception("test-fixture already exists");
        Directory.CreateDirectory(root);
        using var udp=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
        using var broker=new TcpListener(IPAddress.Loopback,0);
        broker.Start();
        var c=new AmbilightConfig{ WledIp="127.0.0.1",WledPort=((IPEndPoint)udp.Client.LocalEndPoint).Port,
            LedTop=96,LedLeft=54,LedRight=54,LedBottom=96,MqttEnabled=true,MqttHost="127.0.0.1",
            MqttBaseTopic="testing", MqttPort=((IPEndPoint)broker.LocalEndpoint).Port, MqttUsername="test",
            Brightness=100, Smoothing=0, OutputEnabled=true, IdleColor=true, TurnOffWled=false, TargetFps=20 };
        File.WriteAllText(Path.Combine(root,"settings.key"),new string('b',64));
        File.WriteAllText(Path.Combine(root,"config.json"),c.ToJson(true));
        var thread=new Thread(AmbilightService.Run){IsBackground=true};
        thread.Start();
        try
        {
            WaitFor(broker.Pending);
            using var socket=broker.AcceptTcpClient(); socket.ReceiveTimeout=4000;
            using var stream=socket.GetStream();
            Packet(stream,out int h); Equal(16,h); stream.Write(new byte[]{32,2,0,0});
            var subscribe=Packet(stream,out h); Equal(130,h);
            stream.Write(new byte[]{144,3,subscribe[0],subscribe[1],0});
            var ids=new HashSet<string>();
            while(true)
            {
                var body=Packet(stream,out h);
                int length=(body[0]<<8)+body[1];
                var topic=Encoding.UTF8.GetString(body,2,length);
                var value=Encoding.UTF8.GetString(body,2+length,body.Length-2-length);
                if(topic=="testing/availability"){Equal("online",value);break;}
                Equal(49,h);
                using var json=JsonDocument.Parse(value);
                var obj=json.RootElement;
                Equal("testing/availability",obj.GetProperty("availability_topic").GetString());
                Equal(true,ids.Add(obj.GetProperty("unique_id").GetString()));
                if(topic.StartsWith("homeassistant/light/"))Equal("testing/set/rgb",obj.GetProperty("rgb_command_topic").GetString());
            }
            Equal(17,ids.Count); Equal(false,udp.Available>0);
            Send(stream,"web","START",true); Thread.Sleep(180);
            Equal(0,AmbilightService.SettingsServer.WebSeconds);
            Send(stream,"web","START");WaitFor(()=>AmbilightService.SettingsServer.WebSeconds>590);
            Equal(false,AmbilightService.ConfigSnapshot().OutputEnabled);
            Send(stream,"web","STOP");WaitFor(()=>AmbilightService.SettingsServer.WebSeconds==0);
            Equal(false,udp.Available>0);
            Send(stream,"enabled","ON",true); Thread.Sleep(150);
            Equal(false,AmbilightService.ConfigSnapshot().OutputEnabled);
            Send(stream,"rgb","17,58,214"); Send(stream,"fixed","ON");
            WaitFor(()=>udp.Available>0);
            IPEndPoint sender=null;
            var bytes=udp.Receive(ref sender);
            Equal(902,bytes.Length);
            for (int i=0;i<300;i++){ Equal((byte)17,bytes[2+i*3]); Equal((byte)58,bytes[3+i*3]); Equal((byte)214,bytes[4+i*3]); }
            AmbilightService.PanelChanged(true);WaitFor(()=>RuntimeStatus.Backend=="disabled");
            AmbilightService.PanelChanged(false);Thread.Sleep(120);Equal(false,AmbilightService.ConfigSnapshot().OutputEnabled);
            Send(stream,"mode","TV-Bild");Thread.Sleep(200);Equal(false,AmbilightService.ConfigSnapshot().OutputEnabled);
            Send(stream,"enabled","ON");WaitFor(()=>RuntimeStatus.Backend=="fallback");
            Send(stream,"smoothing","75");WaitFor(()=>AmbilightService.ConfigSnapshot().Smoothing==75);
            AmbilightService.ResumeAfterPause();WaitFor(()=>RuntimeStatus.Backend=="disabled");
            Send(stream,"enabled","ON");WaitFor(()=>RuntimeStatus.Backend=="fallback");
            Send(stream,"enabled","OFF");WaitFor(()=>RuntimeStatus.Backend=="disabled");
            while(udp.Available>0)udp.Receive(ref sender);
            Thread.Sleep(300);Equal(0,udp.Available);
        }
        finally
        {
            AmbilightService.Stop(); thread.Join(4500); Directory.Delete(root,true);
        }
    }
}
