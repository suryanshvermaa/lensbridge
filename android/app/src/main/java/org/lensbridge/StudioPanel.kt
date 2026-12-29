package org.lensbridge
import androidx.compose.foundation.background
import androidx.compose.foundation.gestures.detectTransformGestures
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.unit.dp
import androidx.compose.ui.viewinterop.AndroidView
import kotlinx.coroutines.flow.MutableStateFlow
import org.json.JSONObject
import org.webrtc.*

object ProgramOutput:VideoSink{
    val state=MutableStateFlow<JSONObject?>(null)
    private var output:VideoSink?=null
    @Synchronized fun bind(view:VideoSink){output=view}
    @Synchronized fun release(view:VideoSink){if(output===view)output=null}
    @Synchronized override fun onFrame(frame:VideoFrame){output?.onFrame(frame)}
}
fun JSONObject.names(key:String)=optJSONArray(key)?.let{array->List(array.length()){array.optString(it)}}.orEmpty()
@Composable fun ProgramVideo(s:StreamService,state:JSONObject,modifier:Modifier,crop:Boolean){
    Box(modifier.background(Color.Black).pointerInput(crop){
        var last=0L
        var dx=0f;var dy=0f;var factor=1f
        detectTransformGestures{_,pan,zoom,_->
            dx+=pan.x;dy+=pan.y;factor*=zoom
            val now=android.os.SystemClock.elapsedRealtime()
            if(now-last>=100){
                val x=dx/size.width;val y=dy/size.height
                s.command("transform"){put("x",x.toDouble());put("y",y.toDouble());put("scale",factor.toDouble());put("crop",crop)}
                dx=0f;dy=0f;factor=1f;last=now
            }
        }
    }){
        AndroidView(factory={context->SurfaceViewRenderer(context).also{
            it.init(Studio.egl.eglBaseContext,null)
            it.setScalingType(RendererCommon.ScalingType.SCALE_ASPECT_FIT)
            ProgramOutput.bind(it)
        }},modifier=Modifier.fillMaxSize(),onRelease={ProgramOutput.release(it);it.release()})
        Text(when{
            !state.optBoolean("live")->"Waiting for OBS plugin"
            state.optBoolean("paused")->"Ⅱ  PAUSED"
            state.optBoolean("recording")->"●  REC   "+state.optLong("elapsed")/1000+" s"
            else->"PROGRAM"
        },Modifier.background(Color(0xc0101820)).padding(6.dp),color=if(state.optBoolean("recording"))Color(0xffff7586) else Color.White)
    }
}
@Composable fun Choice(title:String,items:List<String>,select:(String)->Unit){
    var expanded by remember{mutableStateOf(false)}
    Box{
        OutlinedButton(onClick={expanded=true},enabled=items.isNotEmpty()){Text(title)}
        DropdownMenu(expanded,{expanded=false}){
            items.forEach{name->DropdownMenuItem(text={Text(name)},onClick={expanded=false;select(name)})}
        }
    }
}
@Composable fun StudioPanel(s:StreamService,state:JSONObject,full:()->Unit,pip:()->Unit){
    var crop by remember{mutableStateOf(false)}
    var stop by remember{mutableStateOf(false)}
    var page by remember{mutableStateOf("OBS")}
    Text(state.optString("obs"),style=MaterialTheme.typography.titleMedium)
    ProgramVideo(s,state,Modifier.fillMaxWidth().aspectRatio(state.optDouble("aspect",16.0/9).toFloat().coerceIn(.55f,2.4f)),crop)
    Column(verticalArrangement=Arrangement.spacedBy(3.dp)){
        listOf("left","right").forEach{key->
            val level=state.optDouble(key,0.0).toFloat().coerceIn(0f,1f)
            LinearProgressIndicator(progress={level},modifier=Modifier.fillMaxWidth(),color=if(level>.92f)Color.Red else Color(0xff5ee6ae))
        }
    }
    Row{
        TextButton(onClick=full){Text("Fullscreen")}
        TextButton(onClick=pip){Text("PiP")}
        TextButton(onClick={crop=!crop}){Text(if(crop)"Pinch to crop" else "Pinch to size")}
    }
    val error=state.optString("message")
    if(error.isNotBlank())Text(error,color=MaterialTheme.colorScheme.error)
    Row{
        listOf("OBS","Backdrop","Director").forEach{name->
            TextButton(onClick={page=name}){Text(name,color=if(page==name)MaterialTheme.colorScheme.primary else Color.LightGray)}
        }
    }
    BackgroundPanel(s,page=="Backdrop")
    DirectorPanel(s,state,page=="Director")
    if(page=="OBS"){
        Row{
            val recording=state.optBoolean("recording")
            val paused=state.optBoolean("paused")
            Button(onClick={if(recording)stop=true else s.command("StartRecord")}){Text(if(recording)"Stop REC" else "Record")}
            if(recording) TextButton(onClick={s.command(if(paused)"ResumeRecord" else "PauseRecord")}){Text(if(paused)"Resume" else "Pause")}
            TextButton(onClick={s.command("transform"){put("fit",true)}}){Text("Fit")}
        }
        if(stop)AlertDialog(onDismissRequest={stop=false},title={Text("Stop OBS recording?")},
            confirmButton={TextButton(onClick={stop=false;s.command("StopRecord")}){Text("Stop")}},
            dismissButton={TextButton(onClick={stop=false}){Text("Cancel")}})
        Choice("Scene · "+state.optString("scene"),state.names("scenes")){s.command("scene"){put("name",it)}}
        state.optJSONArray("mics")?.let{array->repeat(array.length()){i->
            val mic=array.getJSONObject(i)
            val muted=mic.optBoolean("muted")
            TextButton(onClick={s.command("mute"){put("name",mic.optString("name"));put("muted",!muted)}}){
                Text((if(muted)"Unmute " else "Mute ")+mic.optString("name"))
            }
        }}
    }
    HorizontalDivider()
}
