namespace QuietAmbilight
{
    internal static class LanSettingsPage
    {
        public const string Html = @"<!doctype html>
<html lang='de'><head><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'>
<title>Frame Licht</title><style>
:root{color-scheme:dark;--bg:#071019;--panel:#112130;--text:#f5f8fb;--muted:#9db0c2;--accent:#62d9ff;--ok:#50e3a4}*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--text);font:16px system-ui,sans-serif}main{max-width:980px;margin:auto;padding:28px}h1{margin:0 0 6px}p{color:var(--muted)}section{background:var(--panel);border:1px solid #2c4358;border-radius:18px;padding:22px;margin:18px 0}.grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(210px,1fr));gap:15px}label{display:flex;flex-direction:column;gap:6px;color:#c9d7e3}input,select,button{font:inherit;color:var(--text);background:#09131d;border:2px solid #314a60;border-radius:10px;padding:11px}input[type=checkbox]{width:24px;height:24px}.toggle{flex-direction:row;align-items:center;justify-content:space-between}button{cursor:pointer;font-weight:700}.primary{background:var(--accent);color:#031019;border-color:var(--accent)}.tests{display:flex;flex-wrap:wrap;gap:10px;margin-top:16px}#message{position:sticky;bottom:12px;background:#0c1a27;border:1px solid #38546c;border-radius:12px;padding:14px;color:var(--ok)}[hidden]{display:none!important}.grid>*{min-width:0}input,select{min-width:0}#powerState{color:var(--ok);font-weight:700}#message{overflow-wrap:anywhere}#toolbar{display:flex;flex-wrap:wrap;gap:14px;align-items:center;margin-top:18px}button:disabled{opacity:.55;cursor:default}#savedPassword{font-size:.85em;color:var(--muted)}@media(max-width:550px){main{padding:14px}section{padding:16px}button{max-width:100%}}</style></head>
<body><main><h1>Frame Licht</h1><p>Temporäre Web-Einrichtung. Die Seite wird nach zehn Minuten automatisch abgeschaltet.</p>
<div id='toolbar'><span id='powerState' role='status'>Lade die Einstellungen vom Fernseher …</span><button id='reload'>Neu laden</button></div><div id='settings' hidden>
<p>Nach dem TV-Start bleibt Ambilight aus. Zum Einschalten in Home Assistant den MQTT-Schalter „Ambilight“ betätigen. Zum Testen zuerst einschalten.</p>
<section><h2>WLED und Streifen</h2><div class='grid'>
<label class='toggle'>Feste Farbe statt TV-Bild<input id='fixedColor' type='checkbox'></label>
<label class='toggle'>Wunschfarbe bei Bildausfall<input id='idleColor' type='checkbox'></label>
<label class='toggle'>Auch WLED ausschalten<input id='turnOffWled' type='checkbox'></label>
<label>Wunschfarbe<input type='color' id='picker' style='width:100%;height:52px;padding:4px'></label>
<label>WLED-IP<input id='wledIp'></label><label>UDP-Port<input id='wledPort' type='number'></label>
<label>LEDs oben<input id='ledTop' type='number'></label><label>LEDs rechts<input id='ledRight' type='number'></label><label>LEDs unten<input id='ledBottom' type='number'></label><label>LEDs links<input id='ledLeft' type='number'></label>
<label>Startversatz in Laufrichtung<input id='mapOffset' type='number'></label><label>Bezugsecke von vorne<select id='startCorner'><option value='0'>Oben links</option><option value='1'>Oben rechts</option><option value='2'>Unten rechts</option><option value='3'>Unten links</option></select></label><label class='toggle'>Im Uhrzeigersinn<input id='clockwise' type='checkbox'></label></div>
<p id='countLabel'></p><p>Versatz 0 beginnt an der Ecke. Vor dem Test speichern. LED 0 leuchtet weiß, die nächsten fünf grün und die letzte rot.</p><div class='tests'><button data-color='start'>LED 0 und Richtung</button><button id='wledCheck'>WLED-Verbindung prüfen</button><button data-color='red'>Rot</button><button data-color='green'>Grün</button><button data-color='blue'>Blau</button><button data-color='white'>Weiß</button><button data-color='off'>Aus</button><button data-color='sides'>LED-Seiten prüfen</button></div><p id='wledCheckResult' role='status'></p></section>
<section><h2>Bild und Reaktion</h2><label class='toggle'>Filmränder automatisch verfolgen<input id='followMovieEdges' type='checkbox'></label><p>Bei schwarzen Balken folgt der Streifen dem sichtbaren Bild, etwa bei 21:9 oder 4:3.</p><p>Glättung 0 für direkte Wechsel, 70 für sanfte Übergänge.</p><p id='captureStatus' role='status'></p><div class='grid'><label>Ziel-FPS<input id='targetFps' type='number'></label><label>Abtastschritt<input id='sampleStride' type='number'></label><label>Helligkeit %<input id='brightness' type='number'></label><label>Glättung %<input id='smoothing' type='number'></label><label>Randtiefe %<input id='bandPercent' type='number'></label><label class='toggle'>HDR/PQ<input id='hdr' type='checkbox'></label><label>HDR-Referenz nits<input id='hdrReferenceNits' type='number'></label></div></section>
<section><h2>Home Assistant · MQTT</h2><div class='grid'><label class='toggle'>MQTT aktiv<input id='mqttEnabled' type='checkbox'></label><label>Broker / Host<input id='mqttHost'></label><label>Port<input id='mqttPort' type='number'></label><label>Benutzer<input id='mqttUsername' autocomplete='off'></label><label>MQTT-Passwort ändern<input id='mqttPassword' type='password' autocomplete='new-password' placeholder='Optional'><span id='savedPassword'></span></label><label class='toggle'>Passwort löschen<input id='clearMqttPassword' type='checkbox'></label><label>Client-ID<input id='mqttClientId'></label><label>Basistopic<input id='mqttBaseTopic'></label><label>Discovery-Präfix<input id='mqttDiscoveryPrefix'></label><label class='toggle'>TLS<input id='mqttTls' type='checkbox'></label></div></section>
<div class='tests'><button id='save' disabled class='primary'>Speichern und Dienst neu laden</button><button id='stop'>Web-Einrichtung beenden</button></div></div><div id='message' role='status'>Verbindung wird hergestellt …</div></main>
<script>
(function () {
  'use strict';
  const byId = id => document.getElementById(id);
  const numbers = {
    wledPort:[1,65535], ledTop:[0,490], ledRight:[0,490], ledBottom:[0,490], ledLeft:[0,490],
    startCorner:[0,3], targetFps:[10,120], sampleStride:[1,12], brightness:[1,100],
    smoothing:[0,99], mapOffset:[0,489], bandPercent:[1,25], hdrReferenceNits:[100,4000], mqttPort:[1,65535]
  };
  const switches = ['clockwise','hdr','followMovieEdges','fixedColor','idleColor','turnOffWled','mqttEnabled','mqttTls'];
  const strings = ['wledIp','mqttHost','mqttUsername','mqttClientId','mqttBaseTopic','mqttDiscoveryPrefix'];
  const message = value => { byId('message').textContent = value; };
  let current, statusTimer, revision=0, busy=false;
  const hex=v=>'#'+['red','green','blue'].map(k=>Number(v[k]).toString(16).padStart(2,'0')).join('');
  const fields=Object.keys(numbers).concat(strings,switches);
  function power(config) {
    byId('powerState').textContent=config.outputEnabled?'Ambilight ist an':'Ambilight ist aus · Einschalten über MQTT';
  }
  async function request(path, data) {
    const controller=typeof AbortController==='function'?new AbortController():null;
    const timeout=setTimeout(()=>{if(controller)controller.abort();},6500);
    try {
      const response=await fetch(path,{
        method:data===undefined?'GET':'POST',cache:'no-store',
        headers:{'Content-Type':'application/json'},
        signal:controller?controller.signal:undefined,
        body:data===undefined?undefined:JSON.stringify(data)
      });
      if(response.status===403) throw new Error('Web-Einrichtung am TV erneut starten und „Neu laden“ wählen.');
      const result=await response.json();
      if(!response.ok) throw new Error(result.error||'HTTP '+response.status);
      return result;
    } catch (e) {
      if(e.name==='AbortError'||e.name==='TypeError')throw new Error('TV nicht erreichbar. Web-Einrichtung am TV prüfen und „Neu laden“ wählen.');
      throw e;
    } finally {clearTimeout(timeout);}
  }
  function password(config) {
    byId('savedPassword').textContent=config.mqttPasswordSet?'Gespeichert · leer lassen zum Beibehalten':'Kein Passwort gespeichert';
  }
  function sync(config) {
    power(config); password(config);
    fields.forEach(id=>{
      const field=byId(id), check=field.type==='checkbox';
      if(field===document.activeElement || config[id]===undefined) return;
      if(check?field.checked!==current[id]:field.value!==String(current[id]))return;
      if(check)field.checked=config[id]; else field.value=config[id];
      current[id]=config[id];
    });
    if(byId('picker')!==document.activeElement && byId('picker').value===hex(current)){
      byId('picker').value=hex(config);
      for(const k of ['red','green','blue']) current[k]=config[k];
    }
    count();
  }
  function render(config) {
    if(!config || !fields.concat(['red','green','blue']).every(k=>config[k]!==undefined))throw new Error('Unvollständige Einstellungen. Bitte neu laden.');
    current = config; power(config); password(config);
    byId('picker').value='#'+['red','green','blue'].map(k=>config[k].toString(16).padStart(2,'0')).join('');
    Object.keys(numbers).concat(strings).forEach(id => { byId(id).value = config[id]; });
    switches.forEach(id => { byId(id).checked = !!config[id]; });
    count(); byId('mqttPassword').value = '';
    byId('clearMqttPassword').checked = false;
  }

  function count(){
    const n=['ledTop','ledRight','ledBottom','ledLeft'].reduce((sum,k)=>sum+Number(byId(k).value),0);
    byId('countLabel').textContent=n+' LEDs · logische Adressen 0 bis '+Math.max(0,n-1);
  }
  document.addEventListener('input', count);
  async function status() {
    if(!current || busy)return;
    const epoch=revision;
    try {
      const s=await request('/api/status');
      const live=await request('/api/config');
      if(epoch!==revision || busy)return;
      sync(live);
      const topBottom = s.movieInsetPercent || 0, leftRight = s.movieSideInsetPercent || 0;
      const source = {ppi:'PPI',standby:'Standby',video:'TV-Bild',fixed:'Feste Farbe',fallback:'Ersatzfarbe',waiting:'Warte auf Bild',disabled:'Aus'}[s.backend] || s.backend;
      byId('captureStatus').textContent = source + ' · ' + s.fps + ' FPS' +
        (topBottom || leftRight ? ' · Filmränder oben/unten ' + topBottom + ' %, links/rechts ' + leftRight + ' %' : '') +
        (s.error ? ' · ' + s.error : '');
    } catch (error) {
      if(epoch===revision)byId('captureStatus').textContent = error.message;
    } finally {
      if(epoch===revision && current && !busy)statusTimer=setTimeout(status,2000);
    }
  }

  async function save() {
    const button = byId('save');
    if (!current || button.disabled) return;
    try {
      const values = {};
      for (const [id, range] of Object.entries(numbers)) {
        const field = byId(id), raw = field.value, value = Number(raw);
        if (!raw || !Number.isInteger(value) || value < range[0] || value > range[1]) {
          field.focus();
          throw new Error('Wert für ' + field.closest('label').textContent.trim() +
            ': ' + range[0] + ' bis ' + range[1] + ' eingeben.');
        }
        values[id] = value;
      }
      if (values.ledTop + values.ledRight + values.ledBottom + values.ledLeft > 490)
        throw new Error('Die Summe der LEDs darf höchstens 490 betragen.');
      switches.forEach(id => { values[id] = byId(id).checked; });
      strings.forEach(id => { values[id] = byId(id).value.trim(); });
      const total=values.ledTop+values.ledRight+values.ledBottom+values.ledLeft;
      if(total<1 || values.mapOffset>=total) throw new Error('Die LED-Summe muss größer als der Versatz sein.');
      ['red','green','blue'].forEach((k,i)=>{values[k]=parseInt(byId('picker').value.substr(1+i*2,2),16);});
      const changes = Object.fromEntries(Object.entries(values).filter(([id, value]) => value !== current[id]));
      const password = byId('mqttPassword').value;
      if (password) changes.mqttPassword = password;
      if (byId('clearMqttPassword').checked) changes.clearMqttPassword = true;
      if (!Object.keys(changes).length) { message('Keine Änderungen.'); return; }
      button.disabled = true; busy=true; revision++; clearTimeout(statusTimer);
      message('Speichere …');
      render(await request('/api/config', changes));
      message('Gespeichert. Der Dienst lädt die Einstellungen neu.');
    } catch (error) {
      message(error.message);
    } finally {
      if(busy){busy=false;button.disabled=false;status();}

    }
  }

  byId('save').onclick = save;
  byId('wledCheck').onclick = async function () {
    const button = byId('wledCheck'), result = byId('wledCheckResult');
    button.disabled = true;
    result.textContent = 'Prüfe die Verbindung vom Fernseher zu WLED …';
    try {
      const status = await request('/api/wled/check');
      const states = {
        thisTv:'WLED empfängt Live-Daten von diesem Fernseher.',
        otherSender:'WLED empfängt Live-Daten von einem anderen Gerät.',
        inactive:'WLED antwortet. Es empfängt gerade keine Live-Daten.',
        unidentified:'WLED empfängt Live-Daten. Die Quelle ist unbekannt.',
        unconfigured:'Bitte zuerst WLED-IP und LED-Anzahl speichern.',
        unreachable:'WLED antwortet von diesem Fernseher aus nicht.',
        unexpected:'Das Ziel liefert keine lesbare WLED-Antwort.'
      };
      result.textContent = states[status.state] || 'WLED-Status unbekannt.';
      if (status.controllerLeds > 0 && status.controllerLeds !== status.configuredLeds)
        result.textContent += ' LEDs: Frame Licht ' + status.configuredLeds + ', WLED ' + status.controllerLeds + '.';
    } catch (error) {
      result.textContent = error.message;
    } finally { button.disabled = false; }
  };
  byId('stop').onclick = async function () {
    try {
      await request('/api/lan/stop', {}); revision++; current=null;
      clearTimeout(statusTimer); byId('settings').hidden=true;
      byId('powerState').textContent='Web-Einrichtung beendet';
      byId('save').disabled = true;
      byId('stop').disabled = true;
      message('Web-Einrichtung beendet.');
    } catch (error) { message(error.message); }
  };

  document.querySelectorAll('[data-color]').forEach(button => {
    button.onclick = async function () {
      try {
        const color = button.getAttribute('data-color');
        await request('/api/test', {color});
        message(color === 'sides' ? 'Oben rot · rechts grün · unten blau · links gelb (5 s)' : 'WLED-Test gesendet.');
      } catch (error) { message(error.message); }
    };
  });

  async function load() {
    if(busy)return;
    busy=true; revision++; clearTimeout(statusTimer);
    byId('reload').disabled=true; byId('save').disabled=true;
    message('Lade gespeicherte Einstellungen …');
    try {
      render(await request('/api/config'));
      byId('settings').hidden=false;byId('stop').disabled=false;
      message('Einstellungen vom Fernseher geladen.');
    } catch(error) {
      byId('powerState').textContent='Verbindung fehlgeschlagen';
      message(error.message);
    } finally {
      busy=false;byId('reload').disabled=false;byId('save').disabled=!current;
      if(current)status();
    }
  }
  byId('reload').onclick=load;
  load();
}());
</script></body></html>";
    }
}
