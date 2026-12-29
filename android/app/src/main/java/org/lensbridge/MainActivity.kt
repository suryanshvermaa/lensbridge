package org.lensbridge

import android.Manifest.permission.*
import android.content.Intent
import android.content.pm.PackageManager.PERMISSION_GRANTED
import android.os.*
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.unit.dp
import androidx.compose.ui.viewinterop.AndroidView
import org.webrtc.SurfaceViewRenderer

class MainActivity:ComponentActivity(){
    companion object {var preview:SurfaceViewRenderer?=null}
    private var full by mutableStateOf(false)
    override fun onPictureInPictureModeChanged(inPip:Boolean,config:android.content.res.Configuration){
        super.onPictureInPictureModeChanged(inPip,config)
        full=inPip
    }
    private var pending:Intent?=null
    private val permissions=registerForActivityResult(ActivityResultContracts.RequestMultiplePermissions()){
        val next=pending ?: return@registerForActivityResult
        pending=null
        if(checkSelfPermission(CAMERA)!=PERMISSION_GRANTED) Studio.status.value="Allow camera access in Settings"
        else if(next.getBooleanExtra("mic",false) && checkSelfPermission(RECORD_AUDIO)!=PERMISSION_GRANTED)
            Studio.status.value="Allow microphone access or disable audio"
        else startForegroundService(next)
    }
    private fun start(mode:Mode,code:String?,mic:Boolean){
        pending=Intent(this,StreamService::class.java).setAction(if(code==null)"scan" else "stream")
            .putExtra("code",code).putExtra("mic",mic).putExtra("mode",mode.toString())
        permissions.launch(buildList {
            add(CAMERA)
            if(mic) add(RECORD_AUDIO)
            if(Build.VERSION.SDK_INT>=33) add(POST_NOTIFICATIONS)
        }.toTypedArray())
    }
    override fun onCreate(state:Bundle?){
        super.onCreate(state)
        setContent {
            MaterialTheme(colorScheme=darkColorScheme(primary=Color(0xff65def9),background=Color(0xff0a1017))) {
                Surface(Modifier.fillMaxSize()){
                    val service by Studio.active.collectAsState()
                    val status by Studio.status.collectAsState()
                    val code by Studio.scanned.collectAsState()
                    val list=remember {runCatching {modes(this).distinctBy{it.id}}.onFailure {android.util.Log.e("LensBridge","Capability query failed",it)}.getOrDefault(emptyList())}
                    var mode by remember {mutableStateOf(list.firstOrNull())}
                    var mic by remember {mutableStateOf(false)}
                    var menu by remember {mutableStateOf(false)}
                    val program by ProgramOutput.state.collectAsState()
                    androidx.activity.compose.BackHandler(full){full=false}
                    if(full && service!=null && program!=null){
                        ProgramVideo(service!!,program!!,Modifier.fillMaxSize(),false)
                        return@Surface
                    }
                    Column(Modifier.verticalScroll(rememberScrollState()).padding(20.dp),verticalArrangement=Arrangement.spacedBy(14.dp)){
                        Row(verticalAlignment=androidx.compose.ui.Alignment.CenterVertically,horizontalArrangement=Arrangement.spacedBy(8.dp)){
                            androidx.compose.foundation.Image(androidx.compose.ui.res.painterResource(R.drawable.ic_lensbridge),null,Modifier.size(48.dp))
                            Text("LensBridge",style=MaterialTheme.typography.headlineLarge)
                        }
                        Text(status,color=MaterialTheme.colorScheme.primary)
                        val current=service
                        if(current!=null){
                            if(program!=null) StudioPanel(current,program!!,{full=true},{
                                val params=android.app.PictureInPictureParams.Builder().setAspectRatio(android.util.Rational(16,9)).build()
                                runCatching{enterPictureInPictureMode(params)}.onFailure{Studio.status.value="Picture in picture unavailable"}
                            })
                            val angle by Studio.angle.collectAsState()
                            val selected by Studio.selected.collectAsState()
                            val output by Studio.output.collectAsState()
                            val ratio=if(angle%180==0)output.first.toFloat()/output.second else output.second.toFloat()/output.first
                            val maxPreview=(androidx.compose.ui.platform.LocalConfiguration.current.screenHeightDp*0.47f).dp
                            Box(Modifier.fillMaxWidth().heightIn(max=maxPreview),contentAlignment=androidx.compose.ui.Alignment.Center){
                              AndroidView(factory={context->SurfaceViewRenderer(context).also{
                                it.init(Studio.egl.eglBaseContext,null)
                                it.setScalingType(org.webrtc.RendererCommon.ScalingType.SCALE_ASPECT_FIT)
                                it.setEnableHardwareScaler(false)
                                preview=it
                                current.track?.addSink(it)
                              }},modifier=Modifier.aspectRatio(ratio),update={it.setMirror(!current.scanning && selected?.front==true)})
                            }
                            DisposableEffect(current){onDispose{
                                preview?.let {current.track?.removeSink(it);it.release()}
                                preview=null
                            }}
                            if(!current.scanning){
                                val taking by current.recording.collectAsState()
                                val note by current.recovery.collectAsState()
                                Button(onClick={current.toggleMaster()}){Text(if(taking)"● Finish master" else "Record local master")}
                                if(note.isNotEmpty())Text(note)
                                if(!taking && program!=null){
                                    val takes=remember(note){current.takes().associateBy{it.name.take(8)+" · "+java.util.Date(it.lastModified())}}
                                    if(takes.isNotEmpty())Choice("Resume or copy master to this PC",takes.keys.toList()){current.recover(takes.getValue(it))}
                                }
                            }
                            Button(onClick={current.finish("Stopped")}){Text("Stop stream")}
                            if(!current.scanning){
                                var offset by remember(selected) {mutableIntStateOf(0)}
                                TextButton(onClick={offset=(offset+90)%360;current.control("rotation",offset.toDouble())}){
                                    Text("Rotate 90° · "+if(offset==0)"Auto" else "+$offset°")
                                }
                                val metrics by Studio.metrics.collectAsState()
                                Text(metrics)
                                Box {
                                    OutlinedButton(onClick={menu=true}){Text("Switch camera")}
                                    DropdownMenu(expanded=menu,onDismissRequest={menu=false}){
                                        list.forEach{choice->DropdownMenuItem(text={Text(choice.label)},onClick={
                                            menu=false;mode=choice;current.switch(choice)
                                        })}
                                    }
                                }
                            }
                            if(!current.scanning) CaptureSize(current)
                            Row {
                                    listOf("1×" to 1.0,"2×" to 2.0,"3×" to 3.0).forEach{(name,v)->
                                        TextButton(onClick={runCatching {current.control("zoom",v)}.onFailure {Studio.status.value="Zoom unavailable"}}){Text(name)}
                                    }
                                }
                                var light by remember(selected) {mutableStateOf(false)}
                                OutlinedButton(onClick={
                                    runCatching {current.control("torch",if(light)0.0 else 1.0);light=!light}
                                        .onFailure {Studio.status.value="Flash unavailable"}
                                }){Text(if(light)"Torch off" else "Torch on")}
                        } else if(mode==null) Text("No compatible Camera2 and AVC mode found.")
                        else {
                            val target=remember(code){runCatching{Invitation(code)}.getOrNull()}
                            if(target==null)Text("Connect over the same Wi-Fi or turn on USB tethering. Select the matching adapter on Windows.")
                            else Button(onClick={start(mode!!,code,mic);Studio.scanned.value=""},modifier=Modifier.fillMaxWidth()){
                                Text("Stream to ${target.host}")
                            }
                            Button(onClick={start(list.firstOrNull{!it.front} ?: mode!!,null,false)},modifier=Modifier.fillMaxWidth()){Text("Scan QR code")}
                            OutlinedTextField(value=code,onValueChange={if(it.length<1024) Studio.scanned.value=it},
                                label={Text("Pairing code")},visualTransformation=androidx.compose.ui.text.input.PasswordVisualTransformation(),singleLine=true)
                            Box {
                                OutlinedButton(onClick={menu=true}) {Text(mode!!.label)}
                                DropdownMenu(expanded=menu,onDismissRequest={menu=false}){
                                    list.forEach{choice->DropdownMenuItem(text={Text(choice.label)},onClick={mode=choice;menu=false})}
                                }
                            }
                            Row {Text("Microphone for OBS   ");Switch(checked=mic,onCheckedChange={mic=it})}
                            if(target==null && code.isNotBlank()) Text("Invalid invitation. Scan a fresh code.")
                        }
                    }
                }
            }
        }
    }
}






