const {chromium}=require('playwright');
const assert=require('node:assert/strict');
const path=require('node:path');
const fs=require('node:fs');
const {pathToFileURL}=require('node:url');
(async()=>{
 const browser=await chromium.launch({channel:'msedge',headless:true});
 try {
  const tv=await browser.newPage({viewport:{width:1920,height:1080}});
  const errors=[];
  tv.on('pageerror',err=>errors.push(err.message));
  await tv.addInitScript(()=>{
   let cb;
   window.actions=[];
   window.tizen={application:{launch(id,y){y()},getCurrentApplication(){return {exit(){window.closedByKey=true}}}},messageport:{
    requestTrustedLocalMessagePort(name){if(name!=='frame-control-replies')throw Error('port');return {addMessagePortListener(f){cb=f}}},
    requestTrustedRemoteMessagePort(appId,messagePortName){return {sendMessage(items){
     if(appId!=='org.frame.control'||messagePortName!=='frame-control-settings')throw Error('target');
     const r=Object.fromEntries(items.map(i=>[i.key,i.value]));
     const status={mqtt:'ON',remote:'ON',power:'on',art:'OFF',volume:'8',mute:'OFF',input:'App · Frame Control',station:'',channel:'',show:'',requested:''};
     const settings={MqttHost:'192.0.2.30',MqttPort:1883,MqttUsername:'',MqttBaseTopic:'frame_control_65',MqttClientId:'frame_control_65',PasswordSet:true,CanUseMqtt:true,MqttTls:false,Remote:true};
     window.actions.push([r.method,r.path,JSON.parse(r.body)]);
     const itemsOut=Object.entries({id:r.id,status:'200',body:JSON.stringify(r.path==='/api/status'?status:settings)}).map(([key,value])=>({key,value}));
     setTimeout(()=>cb(itemsOut,{appId,messagePortName,isTrusted:true}),0);
    }}}
   }};
  });
  await tv.goto(pathToFileURL(path.resolve(__dirname,'../ui/index.html')).href);
  await tv.waitForFunction(()=>document.querySelector('#link').textContent==='MQTT verbunden');
  const get=sel=>tv.locator('#'+sel);
  const checkFit=async()=>assert.deepEqual(await tv.evaluate(()=>Array.from(document.querySelectorAll('button,input,footer,article,section')).filter(e=>e.getBoundingClientRect().bottom>1080||e.getBoundingClientRect().right>1920).map(e=>e.id)),[]);
  assert.equal(await get('connection').textContent(),'Verbunden');
  assert.equal(await get('requested').textContent(),'–');
  for(const field of ['station','show'])assert.equal(await get(field).textContent(),'–');
  await checkFit();
  const out=path.resolve(__dirname,'bin');fs.mkdirSync(out,{recursive:true});
  await tv.screenshot({path:path.join(out,'TV-Vorschau.png')});
  const press=k=>tv.keyboard.press(k);
  await press('Enter');await tv.waitForFunction(()=>document.querySelector('#feedback').textContent.includes('gestartet'));
  await press('ArrowRight');await press('Enter');await get('form').waitFor();
  await checkFit();
  assert.equal(await get('MqttHost').inputValue(),'192.0.2.30');
  assert.equal(await get('MqttPassword').inputValue(),'');
  assert.equal(await get('Remote').isChecked(),true);
  await press('Enter');await press('Escape');
  assert.equal(await get('form').isVisible(),true);
  await press('ArrowUp');await press('ArrowUp');await press('Enter');
  await get('dash').waitFor();
  const save=await tv.evaluate(()=>actions.find(r=>r[0]==='POST'&&r[1]==='/api/config'));
  assert.equal(save[2].MqttPassword,'');
  assert.equal(save[2].MqttPort,1883);
  assert.equal(save[2].Remote,true);
  await press('Escape');
  assert.equal(await tv.evaluate(()=>window.closedByKey),true);
  assert.deepEqual(errors,[]);
  console.log('PASS TV menu, missing metadata, settings, navigation, exit, 1920x1080');
 } finally {await browser.close()}
})().catch(err=>{console.error(err);process.exitCode=1});
