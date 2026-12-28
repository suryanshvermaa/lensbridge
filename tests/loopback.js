// Executed only by the integration harness. Real WebRTC encoder and decoder.
window.testState='starting'
;(async()=>{
 await offer()
 const tx=window.syntheticSender=new RTCPeerConnection({iceServers:[]})
 const pattern=document.createElement('canvas')
 pattern.width=640;pattern.height=360
 const g=pattern.getContext('2d')
 let frame=0
 setInterval(()=>{
  g.fillStyle='#ec2436';g.fillRect(0,0,640,360)
  g.fillStyle='#fff';g.fillRect(40+(frame++%500),30,10,300)
  g.fillText(Date.now().toString(),80,190)
 },33)
 await tx.setRemoteDescription(pc.localDescription)
 tx.addTrack(pattern.captureStream(30).getVideoTracks()[0])
 const audioContext=window.syntheticAudio=new AudioContext({sampleRate:48000})
 const stream=audioContext.createMediaStreamDestination()
 const oscillator=audioContext.createOscillator()
 oscillator.connect(stream);oscillator.start()
 await audioContext.resume()
 tx.addTrack(stream.stream.getAudioTracks()[0])
 tx.ondatachannel=e=>{e.channel.onmessage=m=>{window.testState=JSON.parse(m.data).payload.property}}
 await tx.setLocalDescription(await tx.createAnswer())
 if(tx.iceGatheringState!=='complete')await new Promise(resolve=>{
  tx.onicegatheringstatechange=()=>{if(tx.iceGatheringState==='complete')resolve()}
 })
 await pc.setRemoteDescription(tx.localDescription)
 window.testState='connected'
})().catch(e=>window.testState=e.message)
