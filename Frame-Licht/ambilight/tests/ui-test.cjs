const {chromium}=require('playwright');
const fs=require('fs'), assert=require('node:assert');
const dir=require('path').resolve(__dirname, '..')+'/'; fs.mkdirSync(dir+'tests/bin',{recursive:true});
const base=JSON.parse(fs.readFileSync(dir+'config.example.json'));
const source=fs.readFileSync(dir+'src/LanSettingsPage.cs','utf8');
const lan=source.substring(source.indexOf('<!doctype'),source.lastIndexOf('</html>')+7).replace(/""/g,'"');
(async()=>{
 const browser=await chromium.launch({channel:'msedge',headless:true});
 try {
 const tv=await browser.newPage({viewport:{width:1920,height:1080}});
 const errors=[];const calls=[];
 tv.on('pageerror',e=>errors.push(e.message));tv.on('console',m=>{if(m.type()==='log')calls.push(JSON.parse(m.text()))});
 await tv.addInitScript(c=>{
   let cb;
   window.tizen={application:{launch(id,y){y()}},messageport:{
     requestTrustedLocalMessagePort(){return {addMessagePortListener(f){cb=f}}},
     requestTrustedRemoteMessagePort(id,port){return {sendMessage(items){
       const r=Object.fromEntries(items.map(i=>[i.key,i.value]));
       const d=JSON.parse(r.body);
       if(r.method==='POST')console.log(JSON.stringify({path:r.path,d}));
       if(r.path==='/api/config')Object.assign(c,d);
       let body=r.path==='/api/config'?c:r.path==='/api/status'?{backend:'disabled',fps:0,wledReady:true}:{};
       setTimeout(()=>cb([{key:'id',value:r.id},{key:'status',value:'200'},{key:'body',value:JSON.stringify(body)}],{appId:id,messagePortName:port,isTrusted:true}),1);
     }}}
   }};
 },base);
 await tv.route('http://test.local/**',route=>{
   const name=route.request().url().split('/').pop();
   return ['index.html','app.js','style.css'].includes(name)?route.fulfill({path:dir+'settings-ui/'+name}):route.fulfill({status:200,body:''});
 });
 await tv.goto('http://test.local/index.html');await tv.waitForFunction(()=>document.querySelector('#green').value==='255');
 await tv.screenshot({path:dir+'tests/bin/tv.png'});
 assert.strictEqual(await tv.locator('#outputEnabled').count(),0);
 await tv.keyboard.press('Enter');
 await tv.locator('#saveLight').click();await tv.waitForTimeout(100);
 assert.deepStrictEqual(calls.at(-1).d,{fixedColor:true});
 await tv.locator('#mapOffset').focus();await tv.keyboard.press('ArrowRight');await tv.locator('#saveLayout').click();await tv.waitForTimeout(120);
 assert.deepStrictEqual(calls.at(-1).d,{mapOffset:1});
 await tv.locator('[data-color=start]').click();await tv.waitForTimeout(80);assert.equal(calls.at(-1).d.color,'start');
 await tv.locator('#saveLayout').evaluate(e=>e.scrollIntoView({block:'center'}));await tv.screenshot({path:dir+'tests/bin/layout.png'});
 const web=await browser.newPage({viewport:{width:390,height:844}});
 web.on('pageerror',e=>errors.push(e.message));web.on('dialog',d=>{errors.push('unexpected prompt');d.dismiss()});
 base.smoothing=21;base.brightness=100;base.targetFps=10;base.mqttPasswordSet=true;base.mqttUsername='fixture';delete base.mqttPassword;
 const writes=[];
 await web.route('http://local.test/**',r=>{
   const p=new URL(r.request().url()).pathname;
   if(p==='/')return r.fulfill({body:lan,contentType:'text/html; charset=utf-8'});
   assert.equal(r.request().headers()['x-quiet-lan-code'],undefined);
   if(r.request().method()==='POST') {let patch=r.request().postDataJSON();writes.push(patch);Object.assign(base,patch);}
   return r.fulfill({json:p==='/api/config'?base:{fps:0,backend:'disabled'}});
 });
 await web.goto('http://local.test/');await web.waitForFunction(()=>!document.querySelector('#save').disabled);
 assert.equal(await web.locator('#mqttUsername').inputValue(),'fixture');
 assert.equal(await web.locator('#mqttPassword').inputValue(),'');
 assert.equal(await web.locator('#smoothing').inputValue(),'21');
 assert.equal(await web.locator('#ledTop').inputValue(),'86');
 await web.locator('#ledTop').fill('87');base.ledLeft=51;
 await web.waitForFunction(()=>document.querySelector('#ledLeft').value==='51');
 assert.equal(await web.locator('#ledTop').inputValue(),'87');
 await web.locator('#reload').click();await web.waitForFunction(()=>document.querySelector('#ledTop').value==='86');
 assert.equal(await web.locator('#picker').inputValue(),'#00ff5e');
 await web.locator('#picker').evaluate(el=>el.value='#396fc8');await web.locator('#fixedColor').check();await web.locator('#save').click();
 await web.waitForTimeout(100);
 assert.deepStrictEqual(writes.at(-1),{fixedColor:true,red:57,green:111,blue:200});
 assert.equal(await web.evaluate(()=>document.documentElement.scrollWidth),390);
 assert.deepStrictEqual(errors,[]); console.log('TV remote, partial saves, test trigger, browser config, RGB, mobile width pass');
 } finally {await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1;});
