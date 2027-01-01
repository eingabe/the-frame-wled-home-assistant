// Renders the real settings pages locally, with example responses instead of a TV.
const {chromium}=require('playwright');
const fs=require('node:fs'),path=require('node:path');
const dir=path.resolve(__dirname,'../Frame-Licht/ambilight');
const img=path.resolve(__dirname,'bilder');
fs.mkdirSync(img,{recursive:true});
const cfg=JSON.parse(fs.readFileSync(path.join(dir,'config.example.json'),'utf8'));
Object.assign(cfg,{outputEnabled:true,mqttEnabled:true});
const source=fs.readFileSync(path.join(dir,'src/LanSettingsPage.cs'),'utf8');
const lan=source.substring(source.indexOf('<!doctype'),source.lastIndexOf('</html>')+7).replace(/""/g,'"');
const responses={'/api/config':cfg,'/api/status':{fps:10,backend:'video',wledReady:true,mqttConnected:true,outputEnabled:true},'/api/lan/status':{active:true,url:'http://192.0.2.10:8799/',remainingSeconds:538}};
(async()=>{
 const browser=await chromium.launch({channel:'msedge',headless:true});
 try {
  const tv=await browser.newPage({viewport:{width:1920,height:1080}});
  await tv.addInitScript(data=>{
   let cb;
   window.tizen={application:{launch(id,y){y()}},messageport:{
    requestTrustedLocalMessagePort(){return {addMessagePortListener(f){cb=f}}},
    requestTrustedRemoteMessagePort(appId,messagePortName){return {sendMessage(items){
     const r=Object.fromEntries(items.map(i=>[i.key,i.value]));
     const reply={id:r.id,status:'200',body:JSON.stringify(data[r.path]||{})};
     setTimeout(()=>cb(Object.entries(reply).map(([key,value])=>({key,value})),{appId,messagePortName,isTrusted:true}),1);
    }}}
   }};
  },responses);
  await tv.route('**/*',route=>{
   const name=route.request().url().split('/').pop();
   return ['index.html','app.js','style.css'].includes(name)?route.fulfill({path:path.join(dir,'settings-ui',name)}):route.abort();
  });
  await tv.goto('http://test.local/index.html');
  await tv.waitForFunction(()=>document.querySelector('#mqttState').textContent==='verbunden'&&document.querySelector('#ledTop').value==='86');
  await tv.screenshot({path:path.join(img,'frame-licht.png')});
  const web=await browser.newPage({viewport:{width:1080,height:900}});
  await web.route('**/*',r=>{
   const p=new URL(r.request().url()).pathname;
   if(p==='/')return r.fulfill({body:lan,contentType:'text/html; charset=utf-8'});
   return r.fulfill({json:responses[p]||{}});
  });
  await web.goto('http://local.test/');
  await web.waitForFunction(()=>!document.querySelector('#save').disabled);
  await web.screenshot({path:path.join(img,'web-einrichtung.png'),fullPage:true});
  console.log('Frame Licht and Web UI rendered.');
  fs.copyFileSync(path.resolve(__dirname,'../Frame-Control/tests/bin/TV-Vorschau.png'),path.join(img,'frame-control.png'));
 } finally {await browser.close()}
})().catch(err=>{console.error(err);process.exitCode=1});
