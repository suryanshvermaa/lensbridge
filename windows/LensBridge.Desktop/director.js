// The scores are rule strengths, not calibrated model probabilities.
class Director{
 constructor(link){this.link=link;this.hold=0;this.mode='Manual'}
 configure(m){
  this.mode=['Automatic','Suggest'].includes(m.mode)?m.mode:'Manual'
  this.threshold=clamp(m.threshold,.5,1)
  this.cooldown=clamp(m.cooldown,2,120)*1000
  this.rules=m.rules||{}
  this.link.effects.observe=this.mode==='Manual'?null:data=>this.sample(data,performance.now())
  this.link.state.suggestion=''
  this.link.state.activity=this.mode
  this.previous=null;this.candidate=null
 }
 override(){this.hold=performance.now()+this.cooldown;this.candidate=null}
 sceneChanged(name){
  if(this.scene && this.scene!==name && name!==this.requested)this.override()
  if(this.requested===name)this.requested=null
  this.scene=name
 }
 sample({mask,landmarks},now){
  let pixels=0
  for(let i=0;i<mask.length;i+=8)if(mask[i]>.65)pixels++
  const coverage=pixels*8/mask.length
  const hand=landmarks[0],tip=hand?.[8]
  const distance=(a,b)=>Math.hypot(a.x-b.x,a.y-b.y)
  const motion=tip&&this.previous?distance(tip,this.previous):0
  this.previous=tip
  this.writing=motion>.006&&motion<.18&&tip.y>.48&&distance(tip,hand[4])<.15?now:this.writing
  const product=tip && tip.y<.65 && hand[0].x>.12 && hand[0].x<.88 && distance(hand[0],hand[9])>.13
  const state=this.link.state
  const [activity,score]=
   coverage<.018&&!tip?['Away',.98]:
   now-this.writing<900?['Writing',.87]:
   product?['Showing',.84]:
   this.link.idle<1400?['Demo',.86]:
   now-this.link.voice<700?['Speaking',.89]:['Idle',0]
  const scene=this.rules[activity]
  state.activity=activity+' · '+Math.round(score*100)+'%'
  if(activity!==this.candidate){this.candidate=activity;this.since=now;state.suggestion=''}
  if(!scene||!state.scenes.includes(scene)||scene===state.scene||score<this.threshold||now<this.hold){
   state.suggestion='';return
  }
  if(now-this.since<(activity==='Away'?2200:750))return
  state.suggestion=scene
  if(this.mode==='Automatic'&&this.link.ready){
   this.hold=now+this.cooldown
   this.requested=scene
   this.link.command({action:'scene',name:scene,automatic:true})
  }
 }
}
