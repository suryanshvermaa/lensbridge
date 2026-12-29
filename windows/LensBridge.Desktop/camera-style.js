// These controls live in the receiver, outside the Program feed. No phone
// control permission or OBS connection is needed to process local pixels.
const control=id=>document.getElementById(id)
class CameraStyle {
 constructor(){
  this.custom=null
  this.shape='Rectangle'
  this.local=null
  this.preview=control('styled')
  this.note=control('styleMessage')
  const open=visible=>{
   control('stylePanel').hidden=!visible
   control('showStyle').hidden=visible
   control('showStyle').setAttribute('aria-expanded',String(visible))
   control(visible?'closeStyle':'showStyle').focus()
  }
  control('showStyle').onclick=()=>open(true)
  control('closeStyle').onclick=()=>open(false)
  document.addEventListener('keydown',event=>{
   if(event.key==='Escape'&&!control('stylePanel').hidden)open(false)
  })
  control('shape').onchange=()=>{
   this.shape=control('shape').value
   this.layout()
   this.visibility()
  }
  control('sizing').onchange=()=>this.layout()
  control('pixelWidth').oninput=()=>this.layout()
  for(const id of ['backdrop','color','blur','edge','cut'])
   control(id).oninput=()=>this.configure()
  control('media').onchange=()=>{
   const file=control('media').files[0]
   if(!file)return
   if(!['image/jpeg','image/png','image/webp','video/mp4','video/webm'].includes(file.type)||file.size>32*1024*1024){
    this.note.textContent='Choose a JPEG, PNG, WebP, MP4 or WebM up to 32 MB.'
    return
   }
   this.local?.loadMedia(file)
  }
  control('applyFrame').onclick=()=>this.applySize()
  control('placement').onchange=()=>control('obsWidth').disabled=control('placement').value==='Full canvas'
  control('placeCamera').onclick=async()=>{
   if(!studio?.ready){
    this.note.textContent='Enable OBS WebSocket and Share OBS Program and controls before pairing.'
    return
   }
   const button=control('placeCamera')
   button.disabled=true
   try{
    const [w,h]=this.dimensions(video.videoWidth,video.videoHeight)
    if(!w||!h)throw Error('Start the phone camera first.')
    const size=await studio.placeCamera(control('placement').value,control('obsWidth').valueAsNumber,w/h)
    this.note.textContent='OBS camera box · '+size.boundsWidth+' × '+size.boundsHeight+' px'
   }catch(e){this.note.textContent=e.message}
   finally{button.disabled=false}
  }
  control('resetStyle').onclick=()=>{
   this.shape=control('shape').value='Rectangle'
   control('sizing').value='auto'
   control('backdrop').value='Phone'
   control('radius').value=14
   this.custom=null
   this.configure()
   this.note.textContent='Original size restored. Following phone effects.'
  }
  this.layout()
 }
 get square(){return ['Circle','Square','Hexagon'].includes(this.shape)}
 get active(){return this.shape!=='Rectangle'||!!this.custom||!!this.local?.active||!!studio?.effects.active}
 layout(){
  control('rounding').hidden=this.shape!=='Rounded'
  control('dimensions').hidden=control('sizing').value==='auto'
  control('pixelHeight').disabled=this.square
  if(this.square)control('pixelHeight').value=control('pixelWidth').value
  control('sizeHelp').textContent=this.square?
   'The width sets the diameter or side length. The camera is cropped to the center.':
   'The camera is cropped to fit without stretching. Transparent areas show the scene behind it in OBS.'
 }
 applySize(){
  if(control('sizing').value==='auto'){
   this.custom=null
   this.note.textContent='Matching incoming video.'
  }else{
   const w=control('pixelWidth').valueAsNumber,h=control('pixelHeight').valueAsNumber
   if(![w,h].every(v=>Number.isInteger(v)&&v>=64&&v<=3840&&v%2===0)||w*h>3840*2160||(this.square&&w>2880)){
    this.note.textContent='Use even sides from 64 to 3840 px, up to 8.29 megapixels total.'
    return
   }
   this.custom=[w,h]
   this.note.textContent='Camera output · '+w+' × '+h+' px'
  }
  this.visibility()
 }
 dimensions(w,h){
  if(this.custom)[w,h]=this.custom
  if(this.square){
   const side=this.custom?Math.min(w,2880):Math.min(w,h)
   return [side,side]
  }
  return [w,h]
 }
 configure(){
  const mode=control('backdrop').value
  this.note.textContent=''
  control('pickColor').hidden=mode!=='Solid'
  control('pickMedia').hidden=mode!=='Media'
  control('blurAmount').hidden=mode!=='Blur'
  control('refine').hidden=['Original','Phone'].includes(mode)
  if(mode==='Phone'||mode==='Original'){
   this.local?.close();this.local=null
   control('media').value=''
  }else{
   const note=this.note
   this.local??=new Effects({state:{set message(value){note.textContent=value}}})
   if(mode!=='Media'){this.local.clearAsset();control('media').value=''}
   this.local.configure({mode,color:control('color').value,edge:control('edge').value,
    blur:control('blur').value,cut:Number(control('cut').value)/100})
  }
  this.layout()
  this.visibility()
 }
 visibility(){
  const visible=!!(pc&&this.active)
  if(this.preview.hidden===visible){
   this.preview.hidden=!visible
   document.body.classList.toggle('processing',visible)
  }
 }
 stop(){
  this.preview.hidden=true
  document.body.classList.remove('processing')
  this.preview.width=1
  this.local?.close();this.local=null
  control('media').value=''
  if(control('backdrop').value==='Media')control('backdrop').value='Phone'
 }
 paint(ctx,frame,w,h,sw,sh){
  const mode=control('backdrop').value
  if(!this.local&&!['Original','Phone'].includes(mode))this.configure()
  const scale=Math.max(w/sw,h/sh)
  const cw=w/scale,ch=h/scale
  ctx.clearRect(0,0,w,h)
  ctx.drawImage(frame,(sw-cw)/2,(sh-ch)/2,cw,ch,0,0,w,h)
  if(mode==='Phone')studio?.effects.paint(ctx,w,h)
  else{
   if(studio?.effects.observe)studio.effects.infer(ctx.canvas)
   this.local?.paint(ctx,w,h)
  }
  if(!['Rectangle','Square'].includes(this.shape)){
   ctx.save()
   ctx.resetTransform()
   ctx.globalCompositeOperation='destination-in'
   ctx.beginPath()
   if(this.shape==='Rounded')ctx.roundRect(0,0,w,h,Math.min(w,h)*Number(control('radius').value)/100)
   else if(this.shape==='Hexagon'){
    for(let i=0;i<6;i++){
     const a=i*Math.PI/3
     ctx.lineTo(w/2+w/2*Math.cos(a),h/2+h/2*Math.sin(a))
    }
    ctx.closePath()
   }else ctx.ellipse(w/2,h/2,w/2,h/2,0,0,2*Math.PI)
   ctx.fillStyle='white'
   ctx.fill()
   ctx.restore()
  }
  this.visibility()
 }
}
