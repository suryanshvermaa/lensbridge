const test=require('node:test'),assert=require('node:assert/strict'),vm=require('node:vm'),fs=require('node:fs')
const scope={crypto,TextEncoder,btoa,console}
vm.runInNewContext(fs.readFileSync('windows/LensBridge.Desktop/studio.js','utf8')+';globalThis.Link=StudioLink;globalThis.digest=hash64',scope)
test('OBS authentication uses base64 SHA256',async()=>{
 assert.equal(await scope.digest('abc'),'ungWv48Bz+pBQUDeXa4iI7ADYaOWF3qctBD/YfIAFa0=')
})
test('Transform only an unlocked LensBridge source, in canvas coordinates',async()=>{
 const link=Object.create(scope.Link.prototype)
 link.state={scene:'Main'}
 const item={inputKind:'lensbridge_input_v1',sceneItemEnabled:true,sceneItemId:3,sceneItemTransform:{
  positionX:20,positionY:50,scaleX:1,scaleY:1,boundsType:'OBS_BOUNDS_NONE',sourceWidth:640,sourceHeight:360,
  cropLeft:0,cropRight:0,cropTop:0,cropBottom:0}}
 let update
 link.call=async (key,payload)=>{
  if(key==='GetSceneItemList')return {sceneItems:[{inputKind:'monitor_capture'},item]}
  if(key==='GetVideoSettings')return {baseWidth:1000,baseHeight:500}
  if(key==='SetSceneItemTransform')update=payload
 }
 await link.transform({x:.2,y:-.1,scale:1.2})
 assert.equal(update.sceneItemId,3)
 assert.equal(update.sceneItemTransform.positionX,220)
 assert.equal(update.sceneItemTransform.positionY,0)
 assert.equal(update.sceneItemTransform.scaleX,1.2)
 await link.transform({crop:true,scale:.5})
 assert.equal(update.sceneItemTransform.cropLeft,160)
 item.sceneItemLocked=true
 await assert.rejects(link.transform({fit:true}),/Unlock/)
})
test('Director requires dwell, honors manual hold and never switches in Suggest',()=>{
 const testScope={clamp:(v,a,b)=>Math.min(b,Math.max(a,v)),performance:{now:()=>4000}}
 vm.runInNewContext(fs.readFileSync('windows/LensBridge.Desktop/director.js','utf8')+';globalThis.D=Director',testScope)
 const actions=[]
 const link={effects:{},ready:true,state:{scenes:['Privacy'],scene:'Face'},command:m=>actions.push(m)}
 const director=new testScope.D(link)
 const data={mask:new Float32Array(256),landmarks:[]}
 for(const mode of ['Suggest','Automatic']){
  director.configure({mode,threshold:.8,cooldown:6,rules:{Away:'Privacy'}})
  director.sample(data,1000);director.sample(data,1500)
  assert.equal(actions.length,0)
  director.sample(data,3500)
  assert.equal(link.state.suggestion,'Privacy')
  assert.equal(actions.length,mode==='Suggest'?0:1)
 }
 director.override();director.sample(data,5000);director.sample(data,8000)
 assert.equal(actions.length,1)
 director.configure({mode:'Manual'})
 assert.equal(link.effects.observe,null)
})
test('Laptop placement fits the OBS canvas and leaves other sources alone',async()=>{
 const link=Object.create(scope.Link.prototype)
 let writes=0
 const item={inputKind:'lensbridge_input_v1',sceneItemEnabled:true,sceneItemId:7}
 link.call=async(key,data)=>{
  if(key==='GetCurrentProgramScene')return {currentProgramSceneName:'Live'}
  if(key==='GetSceneItemList')return {sceneItems:[{inputKind:'monitor_capture'},item]}
  if(key==='GetVideoSettings')return {baseWidth:1920,baseHeight:1080}
  if(key==='SetSceneItemTransform'){assert.equal(data.sceneItemId,7);assert.equal(data.sceneName,'Live');writes++}
 }
 const circle=await link.placeCamera('Bottom right',360,1)
 assert.deepEqual([circle.positionX,circle.positionY,circle.boundsWidth,circle.boundsHeight],[1536,696,360,360])
 const full=await link.placeCamera('Full canvas',0,16/9)
 assert.deepEqual([full.positionX,full.positionY,full.boundsWidth,full.boundsHeight],[0,0,1920,1080])
 await assert.rejects(link.placeCamera('Center',900,.5),/width/)
 item.sceneItemLocked=true
 await assert.rejects(link.placeCamera('Center',360,1),/Unlock/)
 assert.equal(writes,2)
})
