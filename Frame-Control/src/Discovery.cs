using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
namespace FrameControl {
    internal sealed partial class HomeAssistantMqtt {
        string Base=>_config.MqttBaseTopic;
        string Id=>_config.MqttClientId;
        void Add(string kind,string key,string title,string action=null,string value=null,string state=null,string icon=null,object options=null){
            var obj=new Dictionary<string,object>{
                {"name",title},{"unique_id",Id+"_"+key},{"availability_topic",Base+"/availability"},
                {"device",new{identifiers=new[]{Id},name="Frame Control",manufacturer="Frame Control",model="The Frame LS03A",sw_version="1.0.2"}}
            };
            if(action!=null)obj["command_topic"]=Base+"/set/"+action;
            if(state!=null)obj["state_topic"]=Base+"/state/"+state;
            if(value!=null)obj["payload_press"]=value;
            if(icon!=null)obj["icon"]="mdi:"+icon;
            if(options!=null)obj["options"]=options;
            if(kind=="number"){obj["min"]=0;obj["max"]=100;obj["mode"]="slider";obj["step"]=1;}
            if(kind=="text"){obj["min"]=1;obj["max"]=4;obj["pattern"]="^[0-9]{1,4}$";obj["mode"]="text";}
            if(kind=="select"||kind=="text")obj["optimistic"]=true;
            Publish("homeassistant/"+kind+"/"+Id+"_"+key+"/config",JsonSerializer.Serialize(obj),true);
        }
        void PublishDiscovery(){
            last.Clear();update=DateTime.MinValue;
            foreach(var pair in Engine.Keys)Add("button","key_"+pair.Key.ToLowerInvariant(),pair.Value,"key",pair.Key,icon:"remote");
            for(int i=0;i<10;i++)Add("button","digit_"+i,"Taste "+i,"key",i.ToString(),icon:"numeric-"+i+"-box-outline");
            Add("button","off","Ausschalten","off","OFF",icon:"power");
            Add("button","refresh","Status abrufen","refresh","READ",icon:"refresh");
            Add("number","volume","Lautstärke","volume",state:"volume",icon:"volume-high");
            Add("switch","mute","Stumm","mute",state:"mute",icon:"volume-off");
            Add("switch","art","Kunstmodus","art",state:"art",icon:"image-frame");
            Add("text","tune","Sender wählen","channel",icon:"numeric",state:"requested");
            Add("select","launch","App starten","app",icon:"apps",options:Catalog.Apps.Keys.OrderBy(n=>n).ToArray());
            Add("select","source","Eingang wählen","input",icon:"video-input-hdmi",options:Engine.Inputs);
            Add("binary_sensor","remote","Fernbedienung verbunden",state:"remote",icon:"remote");
            foreach(var pair in new Dictionary<string,string>{{"power","TV-Status"},{"app","Aktive App"},{"input","Aktiver Eingang"},
              {"station","Sendername"},{"channel","Sendernummer"},{"show","Sendung"},{"requested","Letzte Senderwahl"},
              {"dlna","DLNA-Titel"},{"note","Hinweis"},{"connection","Kopplung"}})
                Add("sensor",pair.Key,pair.Value,state:pair.Key,icon:pair.Key=="app"?"apps":"television");
        }
        readonly Dictionary<string,string> last=new Dictionary<string,string>();
        DateTime update;
        void PublishState(){
            var now=DateTime.UtcNow;
            bool renew=now>=update;
            if(renew)update=now.AddSeconds(35);
            foreach(string k in new[]{"volume","mute","art","remote","power","app","input","station","channel","show","requested","dlna","note","connection"}){
                string v=Engine.Get(k);
                if(k=="power")v=v=="on"?(Engine.Get("art")=="ON"?"Kunstmodus":"Ein"):v=="standby"?"Standby":"Unbekannt";
                if(k=="note"&&v=="")v="OK";
                if(v.Length==0 && (k=="art"||k=="mute"||k=="volume"||k=="requested"))continue;
                if(v.Length==0)v="unknown";
                if(!renew&&last.TryGetValue(k,out string old)&&old==v)continue;
                Publish(Base+"/state/"+k,v,false);
                last[k]=v;
            }
        }
    }
}
