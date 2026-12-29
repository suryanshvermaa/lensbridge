let api,files,segmenter,hands
const input=new OffscreenCanvas(256,256)
const context=input.getContext('2d',{willReadFrequently:true})
self.onmessage=async({data:{image,detect}})=>{
 try{
  api??=await import('./vision/vision.js')
  files??=await api.FilesetResolver.forVisionTasks(new URL('vision',self.location.href).href)
  segmenter??=await api.ImageSegmenter.createFromOptions(files,{
   baseOptions:{modelAssetPath:'vision/selfie_segmenter.tflite'},outputConfidenceMasks:true,outputCategoryMask:false
  })
  context.drawImage(image,0,0,256,256)
  let mask
  segmenter.segment(input,result=>{mask=result.confidenceMasks[0].getAsFloat32Array().slice()})
  let landmarks=[]
  if(detect){
   hands??=await api.HandLandmarker.createFromOptions(files,{baseOptions:{modelAssetPath:'vision/hand_landmarker.task'},numHands:2})
   landmarks=hands.detect(input).landmarks
  }
  self.postMessage({mask,landmarks},[mask.buffer])
 }catch(e){self.postMessage({error:String(e.message).slice(0,160)})}
 finally{image.close()}
}
