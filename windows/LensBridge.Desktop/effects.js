class Effects{
 constructor(link){
  this.link=link
  this.mode='Original'
  this.mask=document.createElement('canvas')
  this.mask.width=this.mask.height=256
  this.small=this.mask.getContext('2d')
  this.last=0
 }
 get active(){return this.mode!=='Original'||!!this.observe}
 configure(m){
  if(!['Original','Transparent','Blur','Green','Chroma','Solid','Media'].includes(m.mode))return
  this.mode=m.mode;this.failed=false
  this.blur=clamp(m.blur,1,40)
  this.edge=clamp(m.edge,0,15)
  this.cut=clamp(m.cut,0.05,.95)
  this.color=/^#[0-9a-f]{6}$/i.test(m.color)?m.color:'#20324c'
  this.link.state.message=''
 }
 asset(m){
  try{
   if(m.start){
    if(!['video/mp4','video/webm','image/jpeg','image/png','image/webp'].includes(m.mime))throw Error()
    this.chunks=[];this.mime=m.mime;this.bytes=0
   }else if(m.end){
    if(!this.chunks?.length)throw Error()
    this.loadMedia(new Blob(this.chunks,{type:this.mime}))
    this.chunks=null
   }else{
    const bytes=Uint8Array.from(atob(m.data),c=>c.charCodeAt(0))
    this.bytes+=bytes.length
    if(this.bytes>32*1024*1024)throw Error()
    this.chunks.push(bytes)
   }
  }catch{this.chunks=null;this.link.state.message='Use a supported photo or clip up to 32 MB'}
 }
 loadMedia(blob){
  this.clearAsset()
  this.url=URL.createObjectURL(blob)
  const source=this.media=document.createElement(blob.type.startsWith('image')?'img':'video')
  source.muted=true;source.loop=true;source.playsInline=true
  source.onerror=()=>{if(source===this.media)this.link.state.message='Cannot decode background'}
  source.src=this.url
  if(source.play)source.play().catch(()=>source.onerror())
 }
 clearAsset(){
  this.media?.pause?.()
  if(this.url)URL.revokeObjectURL(this.url)
  this.media=null;this.url=null
 }
 close(){this.clearAsset();this.worker?.terminate();this.worker=null;this.closed=true}
 fail(error){
  this.failed=true;this.busy=false;this.worker?.terminate();this.worker=null
  this.link.state.message='Local vision failed · '+error
 }
 infer(canvas){
  if(this.busy||this.failed||performance.now()-this.last<(this.observe?175:95))return
  this.last=performance.now()
  this.busy=true
  if(!this.worker){
   this.worker=new Worker('vision-worker.js')
   this.worker.onerror=e=>this.fail(e.message)
   this.worker.onmessage=({data})=>{
    this.busy=false
    if(data.error)return this.fail(data.error)
    this.probability=data.mask
    this.observe?.(data)
   }
  }
  createImageBitmap(canvas,{resizeWidth:256,resizeHeight:256}).then(image=>{
   if(this.worker)this.worker.postMessage({image,detect:!!this.observe},[image])
   else image.close()
  }).catch(e=>this.fail(e.message))
 }
 paint(ctx,w,h){
  if(!this.active)return
  if(this.observe||!['Original','Chroma'].includes(this.mode))this.infer(ctx.canvas)
  if(this.mode==='Original')return
  ctx.save()
  ctx.resetTransform()
  if(this.mode==='Chroma'){
   const image=ctx.getImageData(0,0,w,h),p=image.data
   for(let i=0;i<p.length;i+=4){
    const green=p[i+1]-Math.max(p[i],p[i+2])
    p[i+3]=255*clamp((this.cut*180-green)/(5+this.edge*4),0,1)
    p[i+1]=Math.min(p[i+1],Math.max(p[i],p[i+2])+15)
   }
   ctx.putImageData(image,0,0);ctx.restore();return
  }
  if(!this.probability){ctx.restore();return}
  if(this.mode==='Blur'){
   this.back??=document.createElement('canvas')
   this.back.width=320;this.back.height=Math.max(1,Math.round(h*320/w))
   const b=this.back.getContext('2d')
   b.filter='blur('+this.blur*.5+'px)'
   b.drawImage(ctx.canvas,-20,-20,360,this.back.height+40)
  }
  const a=this.small.createImageData(256,256)
  for(let i=0;i<this.probability.length;i++)
   a.data[i*4+3]=255*clamp((this.probability[i]-this.cut)*5+.5,0,1)
  this.small.putImageData(a,0,0)
  ctx.globalCompositeOperation='destination-in'
  ctx.filter=this.edge?'blur('+this.edge+'px)':'none'
  ctx.drawImage(this.mask,0,0,w,h)
  ctx.filter='none'
  ctx.globalCompositeOperation='destination-over'
  if(this.mode==='Blur')ctx.drawImage(this.back,0,0,w,h)
  if(this.mode==='Solid'||this.mode==='Green'){
   ctx.fillStyle=this.mode==='Green'?'#00ff00':this.color
   ctx.fillRect(0,0,w,h)
  }
  if(this.mode==='Media'&&this.media && (this.media.naturalWidth||this.media.readyState>=2)){
   const mw=this.media.naturalWidth||this.media.videoWidth,mh=this.media.naturalHeight||this.media.videoHeight
   const scale=Math.max(w/mw,h/mh)
   ctx.drawImage(this.media,(w-mw*scale)/2,(h-mh*scale)/2,mw*scale,mh*scale)
  }
  ctx.restore()
 }
}
