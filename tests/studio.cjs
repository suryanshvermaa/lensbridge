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
