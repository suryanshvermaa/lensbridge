let studio, programBytes
const hash64=async text=>btoa(String.fromCharCode(...new Uint8Array(await crypto.subtle.digest('SHA-256',new TextEncoder().encode(text)))))
const clamp=(v,min,max)=>Math.max(min,Math.min(max,Number(v)||0))
class StudioLink{
 constructor(conn,password){
  this.effects=new Effects(this)
  this.director=new Director(this)
  this.canvas=document.createElement('canvas')
  this.canvas.width=640;this.canvas.height=360
  this.ctx=this.canvas.getContext('2d',{alpha:false})
  this.track=this.canvas.captureStream(15).getVideoTracks()[0]
  this.track.contentHint='detail'
  conn.addTransceiver(this.track,{direction:'sendonly',sendEncodings:[{maxBitrate:850000,maxFramerate:15}]})
  this.password=password
  this.state={type:'studio.state',recording:false,paused:false,scenes:[],scene:'',mics:[],live:false}
  this.pending=new Map()
  this.chain=Promise.resolve()
  this.last=0
 }
 start(){
  this.checkClock()
  this.clock=setInterval(()=>this.checkClock(),3000)
  this.open()
  this.poll=setInterval(()=>{
   if(this.take && Date.now()-this.decoded>500 && !this.stalled){
    this.stalled=true;this.log('gap',this.decoded)
   }
   if(performance.now()-this.last>800){this.last=performance.now();send('poll')}
   this.publish()
  },250)
  this.refresh=setInterval(()=>this.update(),1400)
  this.last=performance.now()
  send('poll')
 }
 checkClock(){
  if(dc?.readyState==='open')dc.send(JSON.stringify({type:'clock',sent:Date.now()}))
 }
 sync(m){
  const now=Date.now(),rtt=now-m.sent
  if(rtt>=0&&rtt<(this.best??1000)&&Number.isFinite(m.phone)){
   this.best=rtt;this.offset=m.phone-now+rtt/2
  }
 }
 log(event,at=Date.now(),extra={}){
  if(!this.take||studio!==this)return
  const ms=Math.max(0,Math.round(at+(this.offset||0)-this.take.start))
  const {scene,recording,paused}=this.state
  const elapsed=recording&&!paused?Math.max(0,Math.round(this.state.elapsed+at-this.recordAt)):undefined
  send('timeline',{payload:{event,ms,id:this.take.id,scene,recording,paused,elapsed,rtt:this.best,...extra}})
 }
 decodedFrame(){
  if(!this.take)return
  const now=Date.now()
  if(this.stalled||now-this.decoded>500){
   if(!this.stalled)this.log('gap',this.decoded)
   this.log('resume',now)
  }
  this.stalled=false;this.decoded=now
 }
 publish(){
  if(this===studio && dc?.readyState==='open' && dc.bufferedAmount<32768)
   dc.send(JSON.stringify(this.state))
 }
 frame(m){
  if(m.idle!=null)this.idle=m.idle
  if(!this.poll)return
  if(m.w && programBytes){
   const src=new Uint32Array(programBytes,0,m.w*m.h)
   if(this.canvas.width!==m.w||this.canvas.height!==m.h){
    this.canvas.width=m.w;this.canvas.height=m.h
    this.image=null
   }
   this.image??=this.ctx.createImageData(m.w,m.h)
   const dst=new Uint32Array(this.image.data.buffer)
   for(let i=0;i<src.length;i++){
    const p=src[i]
    dst[i]=0xff000000|(p&0xff00)|((p&255)<<16)|((p>>16)&255)
   }
   this.ctx.putImageData(this.image,0,0)
   Object.assign(this.state,{live:true,left:m.left,right:m.right,aspect:m.w/m.h})
  }else if(!m.live){
   this.ctx.clearRect(0,0,this.canvas.width,this.canvas.height)
   Object.assign(this.state,{live:false,left:0,right:0})
  }
  this.last=performance.now()
  clearTimeout(this.next)
  this.next=setTimeout(()=>{if(studio===this)send('poll')},42)
 }
 open(){
  if(this!==studio)return
  this.state.obs='Connecting to OBS'
  const socket=this.ws=new WebSocket('ws://127.0.0.1:4455')
  socket.onmessage=async e=>{
   if(this!==studio||socket!==this.ws)return
   try{
    const {op,d}=JSON.parse(e.data)
    if(op===0){
     const auth=d.authentication
     const authentication=auth?await hash64(await hash64(this.password+auth.salt)+auth.challenge):undefined
     socket.send(JSON.stringify({op:1,d:{rpcVersion:1,authentication,eventSubscriptions:0}}))
    }else if(op===2){
     this.ready=true;this.state.obs='OBS connected';this.update()
    }else if(op===7){
     const cb=this.pending.get(d.requestId)
     if(cb){this.pending.delete(d.requestId);cb(d)}
    }
   }catch{socket.close()}
  }
  socket.onclose=e=>{
   this.ready=false
   this.state.obs=e.code===4009?'Check OBS password and pair again':'Enable OBS WebSocket on port 4455'
   if(e.code!==4009 && studio===this)this.retry=setTimeout(()=>this.open(),5000)
  }
 }
 call(requestType,requestData={}){
  return new Promise((resolve,reject)=>{
   if(!this.ready)return reject(Error('OBS is offline'))
   const requestId=crypto.randomUUID()
   const timeout=setTimeout(()=>{this.pending.delete(requestId);reject(Error('OBS timed out'))},3000)
   this.pending.set(requestId,d=>{
    clearTimeout(timeout)
    if(d.requestStatus.result)resolve(d.responseData||{})
    else reject(Error(requestType+' failed · '+d.requestStatus.code))
   })
   this.ws.send(JSON.stringify({op:6,d:{requestType,requestData,requestId}}))
  })
 }
 async update(){
  if(!this.ready||this.updating)return
  this.updating=true
  try{
   const [scenes,rec,inputs]=await Promise.all([this.call('GetSceneList'),this.call('GetRecordStatus'),this.call('GetInputList')])
   const mics=inputs.inputs.filter(x=>/wasapi_input_capture|lensbridge_input|asio_input/.test(x.inputKind)).slice(0,12)
   const levels=await Promise.all(mics.map(async x=>({name:x.inputName,muted:(await this.call('GetInputMute',{inputName:x.inputName})).inputMuted})))
   this.director.sceneChanged(scenes.currentProgramSceneName)
   this.recordAt=Date.now()
   Object.assign(this.state,{recording:rec.outputActive,paused:rec.outputPaused,elapsed:rec.outputDuration,
    scenes:scenes.scenes.slice(0,60).map(x=>x.sceneName),scene:scenes.currentProgramSceneName,mics:levels})
   if(this.take && rec.outputActive && !rec.outputPaused)await this.layout()
  }catch(e){this.state.message=e.message}finally{this.updating=false}
 }
 async layout(){
  const sceneName=this.state.scene
  const {sceneItems}=await this.call('GetSceneItemList',{sceneName})
  const cameras=sceneItems.filter(x=>x.inputKind==='lensbridge_input_v1'&&x.sceneItemEnabled)
  const t=cameras[0]?.sceneItemTransform
  const plain=cameras.length===1&&t?.alignment===5&&t.rotation===0&&t.boundsType==='OBS_BOUNDS_NONE'&&
    t.scaleX>0&&t.scaleY>0&&!t.cropTop&&!t.cropBottom&&!t.cropLeft&&!t.cropRight
  if(!plain){this.log('layout',Date.now(),{rect:null});return}
  const v=await this.call('GetVideoSettings')
  const x=v.outputWidth/v.baseWidth,y=v.outputHeight/v.baseHeight
  const rect=[t.positionX*x,t.positionY*y,t.width*x,t.height*y].map(Math.round)
  this.log('layout',Date.now(),{rect})
 }
 async placeCamera(position,width,aspect){
  const {currentProgramSceneName:sceneName}=await this.call('GetCurrentProgramScene')
  const {sceneItems}=await this.call('GetSceneItemList',{sceneName})
  const item=sceneItems.find(x=>x.inputKind==='lensbridge_input_v1'&&x.sceneItemEnabled)
  if(!item)throw Error('Add LensBridge Camera to the active scene')
  if(item.sceneItemLocked)throw Error('Unlock LensBridge Camera in OBS')
  const {baseWidth:w,baseHeight:h}=await this.call('GetVideoSettings')
  const full=position==='Full canvas'
  const height=Math.round(width/aspect)
  if(!full&&(!Number.isInteger(width)||width<32||width>w||height<2||height>h))
   throw Error('Choose a width between 32 and '+Math.floor(Math.min(w,h*aspect))+' pixels.')
  const dx=full?0:w-width,dy=full?0:h-height
  const margin=Math.min(24,Math.floor(dx/2),Math.floor(dy/2))
  const next={
   positionX:position==='Center'?Math.round(dx/2):position.endsWith('right')?dx-margin:margin,
   positionY:position==='Center'?Math.round(dy/2):position.startsWith('Bottom')?dy-margin:margin,
   alignment:5,boundsType:'OBS_BOUNDS_SCALE_INNER',boundsAlignment:0,
   boundsWidth:full?w:width,boundsHeight:full?h:height,rotation:0,
   cropLeft:0,cropRight:0,cropTop:0,cropBottom:0
  }
  await this.call('SetSceneItemTransform',{sceneName,sceneItemId:item.sceneItemId,sceneItemTransform:next})
  return next
 }
 async transform(m){
  const sceneName=this.state.scene
  const {sceneItems}=await this.call('GetSceneItemList',{sceneName})
  const item=sceneItems.find(x=>x.inputKind==='lensbridge_input_v1' && x.sceneItemEnabled)
  if(!item)throw Error('Add LensBridge Camera to the active scene')
  if(item.sceneItemLocked)throw Error('Unlock LensBridge Camera in OBS')
  const {baseWidth:w,baseHeight:h}=await this.call('GetVideoSettings')
  const t=item.sceneItemTransform
  const scale=clamp(m.scale,0.25,4)
  const next={positionX:t.positionX+w*clamp(m.x,-1,1),positionY:t.positionY+h*clamp(m.y,-1,1)}
  if(m.crop){
   const delta=(1-scale)/2
   for(const [key,size] of [['cropLeft',t.sourceWidth],['cropRight',t.sourceWidth],['cropTop',t.sourceHeight],['cropBottom',t.sourceHeight]])
    next[key]=Math.round(clamp(t[key]+delta*size,0,size*.45))
  }else if(t.boundsType==='OBS_BOUNDS_NONE'){
   next.scaleX=t.scaleX*scale;next.scaleY=t.scaleY*scale
  }else{next.boundsWidth=t.boundsWidth*scale;next.boundsHeight=t.boundsHeight*scale}
  if(m.fit)Object.assign(next,{positionX:0,positionY:0,alignment:5,boundsType:'OBS_BOUNDS_SCALE_INNER',boundsWidth:w,boundsHeight:h,cropLeft:0,cropRight:0,cropTop:0,cropBottom:0})
  await this.call('SetSceneItemTransform',{sceneName,sceneItemId:item.sceneItemId,sceneItemTransform:next})
 }
 command(m){
  if(m.action==='take'&&/^[a-f0-9-]{36}$/.test(m.id)&&Number.isSafeInteger(m.start)){
   this.take=m;this.decoded=Date.now();this.stalled=false;this.log('start');return
  }
  if(m.action==='finishTake'){this.log('end');this.take=null;return}
  if(m.action==='director'){this.director.configure(m);return}
  if(m.action==='scene'&&!m.automatic)this.director.override()
  if(m.action==='background'){this.effects.configure(m);return}
  if(m.action==='asset'){this.effects.asset(m);return}
  if(this.queued>=6)return
  this.queued=(this.queued||0)+1
  this.chain=this.chain.then(async()=>{
   if(studio!==this)return
   this.state.message=''
   if(['StartRecord','StopRecord','PauseRecord','ResumeRecord'].includes(m.action))await this.call(m.action)
   else if(m.action==='scene'&&this.state.scenes.includes(m.name))await this.call('SetCurrentProgramScene',{sceneName:m.name})
   else if(m.action==='mute'&&this.state.mics.some(x=>x.name===m.name))await this.call('SetInputMute',{inputName:m.name,inputMuted:!!m.muted})
   else if(m.action==='transform')await this.transform(m)
   else throw Error('Command unavailable')
   if(m.action!=='transform')await this.update()
  }).catch(e=>{this.state.message=e.message}).finally(()=>{this.queued--;this.publish()})
 }
 close(){
  if(this.closed)return
  this.closed=true
  this.log('disconnect');clearInterval(this.clock)
  this.effects.close()
  clearInterval(this.poll);clearInterval(this.refresh);clearTimeout(this.retry);clearTimeout(this.next)
  this.poll=null
  this.ws?.close();this.track.stop();this.password=''
  this.ctx.clearRect(0,0,this.canvas.width,this.canvas.height)
 }
}
