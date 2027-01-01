(function () {
  'use strict';
  var serviceId = 'org.frame.control';
  var servicePort = 'frame-control-settings';
  var replyPort;
  var requests = Object.create(null);
  var nextRequestId = 0;
  function onServiceReply(items, sender) {
    if (!sender || sender.appId !== serviceId || sender.messagePortName !== servicePort || !sender.isTrusted) return;
    var reply = Object.create(null);
    items.forEach(function (item) { reply[item.key] = item.value; });
    var finish = requests[reply.id];
    if (!finish) return;

    var response;
    try { response = JSON.parse(reply.body); }
    catch (_) { finish(new Error('Ungültige Antwort vom Dienst')); return; }
    var status = Number(reply.status);
    if (status >= 200 && status < 300) finish(null, response);
    else finish(new Error((response && response.error) || 'Dienstfehler ' + status));
  }

  function request(method, path, data, done) {
    var id = String(++nextRequestId);
    var timer = setTimeout(function () {
      finish(new Error('Der Dienst antwortet nicht.'));
    }, 3500);
    function finish(err, result) {
      if (!requests[id]) return;
      delete requests[id];
      clearTimeout(timer);
      done(err, result);
    }
    requests[id] = finish;

    try {
      if (!replyPort) {
        var local = tizen.messageport.requestTrustedLocalMessagePort('frame-control-replies');
        local.addMessagePortListener(onServiceReply);
        replyPort = local;
      }
      var remote = tizen.messageport.requestTrustedRemoteMessagePort(serviceId, servicePort);
      remote.sendMessage([
        {key:'id', value:id},
        {key:'method', value:method},
        {key:'path', value:path},
        {key:'body', value:JSON.stringify(data || {})}
      ], replyPort);
    } catch (e) { finish(new Error('Dienst nicht erreichbar' + (e.name ? ' (' + e.name + ')' : ''))); }
  }

  var id=function(k){return document.getElementById(k);};
  var keys=['MqttHost','MqttPort','MqttUsername','MqttPassword','MqttBaseTopic','MqttClientId','CanUseMqtt','MqttTls','Remote'];
  function text(k,v){id(k).textContent=v||'–';}
  function msg(m){text('feedback',m);}
  function status(){
    request('GET','/api/status',null,function(e,s){
      if(e){text('link','Dienst nicht erreichbar');id('link').className='';}
      else{
        text('link',s.mqtt==='ON'?'MQTT verbunden':'MQTT aus');id('link').className=s.mqtt==='ON'?'online':'';
        text('connection',s.remote==='ON'?'Verbunden':s.connection||'Warte auf Home Assistant');
        text('tip',s.remote==='ON'?'Die Fernbedienung ist bereit. Mit Zurück zum TV wechseln und über Home Assistant steuern.':'MQTT und die Automation „Frame Control“ in Home Assistant prüfen.');
        text('power',s.power==='on'?'Ein':s.power==='standby'?'Standby':'–');
        text('art',s.art==='ON'?'Ein':s.art==='OFF'?'Aus':'–');
        text('volume',s.volume);text('mute',s.mute==='ON'?'Stumm':s.mute==='OFF'?'Ein':'–');
        text('station',[s.channel,s.station].filter(Boolean).join(' · '));
        ['show','input','requested'].forEach(function(k){text(k,s[k]);});
      }
      setTimeout(status,1800);
    });
  }
  function showForm(editing){
    id('form').hidden=!editing;id('dash').hidden=editing;
    id('MqttPassword').value='';id(editing?'MqttHost':'config').focus();
  }
  id('pair').onclick=function(){
    msg('Anfrage wird gesendet …');
    request('POST','/api/check',{},function(e){msg(e?e.message:'Verbindungsprüfung gestartet.');});
  };
  id('config').onclick=function(){
    request('GET','/api/config',null,function(e,c){
      if(e){msg(e.message);return;}
      keys.forEach(function(k){var a=id(k);if(a.type==='checkbox')a.checked=!!c[k];else a.value=c[k]||'';});
      showForm(true);msg(c.PasswordSet?'MQTT-Passwort gespeichert · leer lassen zum Beibehalten':'Bitte die MQTT-Verbindung einrichten.');
    });
  };
  id('save').onclick=function(){
    var c={};
    keys.forEach(function(k){var a=id(k);c[k]=a.type==='checkbox'?a.checked:a.type==='number'?Number(a.value):a.type==='password'?a.value:a.value.trim();});
    request('POST','/api/config',c,function(e){
      if(e){msg(e.message);return;}showForm(false);msg('Verbindungseinstellungen gespeichert.');
    });
  };
  id('cancel').onclick=function(){showForm(false);msg('Eingaben verworfen.');};
  function field(el){return el.tagName==='INPUT'&&el.type!=='checkbox';}
  document.querySelectorAll('input').forEach(function(el){if(field(el)){el.readOnly=true;el.onblur=function(){el.readOnly=true;};}});
  document.addEventListener('keydown',function(e){
    var a=document.activeElement, key=e.keyCode;
    if(key===10009||key===27){
      e.preventDefault();
      if(field(a)&&!a.readOnly){a.readOnly=true;a.blur();a.focus();}
      else if(!id('form').hidden)showForm(false);
      else try{tizen.application.getCurrentApplication().exit();}catch(_){}
      return;
    }
    if(field(a)&&!a.readOnly)return;
    if(key>=37&&key<=40){
      e.preventDefault();
      var list=Array.prototype.slice.call(document.querySelectorAll(id('form').hidden?'#dash button':'#form input,#form button'));
      var n=list.indexOf(a)+(key===37||key===38?-1:1);
      list[(n+list.length)%list.length].focus();
    }
    if(key===13&&!e.repeat){
      e.preventDefault();
      if(field(a)){a.readOnly=false;a.focus();a.select();}
      else if(a.type==='checkbox')a.checked=!a.checked;
      else if(a.tagName==='BUTTON')a.click();
    }
  });
  id('pair').focus();
  try{tizen.application.launch(serviceId,function(){setTimeout(status,600);},status);}catch(e){status();}
}());
