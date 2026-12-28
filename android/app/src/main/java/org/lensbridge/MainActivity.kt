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
                    val list=remember {runCatching {modes(this)}.onFailure {android.util.Log.e("LensBridge","Capability query failed",it)}.getOrDefault(emptyList())}
                    var mode by remember {mutableStateOf(list.firstOrNull())}
                    var mic by remember {mutableStateOf(false)}
                    var menu by remember {mutableStateOf(false)}
                    Column(Modifier.verticalScroll(rememberScrollState()).padding(20.dp),verticalArrangement=Arrangement.spacedBy(14.dp)){
                        Row(verticalAlignment=androidx.compose.ui.Alignment.CenterVertically,horizontalArrangement=Arrangement.spacedBy(8.dp)){
                            androidx.compose.foundation.Image(androidx.compose.ui.res.painterResource(R.drawable.ic_lensbridge),null,Modifier.size(48.dp))
                            Text("LensBridge",style=MaterialTheme.typography.headlineLarge)
                        }
                        Text(status,color=MaterialTheme.colorScheme.primary)
                        val current=service
                        if(current!=null){
                            AndroidView(factory={context->SurfaceViewRenderer(context).also{
                                it.init(Studio.egl.eglBaseContext,null)
                                preview=it
                                current.track?.addSink(it)
                            }},modifier=Modifier.fillMaxWidth().height(340.dp))
                            DisposableEffect(current){onDispose{
                                preview?.let {current.track?.removeSink(it);it.release()}
                                preview=null
                            }}
                            Button(onClick={current.finish("Stopped")}){Text("Stop")}
                            if(!current.scanning){
                                val metrics by Studio.metrics.collectAsState()
                                Text(metrics)
                                Box {
                                    OutlinedButton(onClick={menu=true}){Text("Switch camera or resolution")}
                                    DropdownMenu(expanded=menu,onDismissRequest={menu=false}){
                                        list.forEach{choice->DropdownMenuItem(text={Text(choice.toString())},onClick={
                                            menu=false;mode=choice;current.switch(choice)
                                        })}
                                    }
                                }
                                Row {
                                    listOf("1×" to 1.0,"2×" to 2.0,"3×" to 3.0).forEach{(name,v)->
                                        TextButton(onClick={runCatching {current.control("zoom",v)}.onFailure {Studio.status.value="Zoom unavailable"}}){Text(name)}
                                    }
                                }
                                var light by remember {mutableStateOf(false)}
                                OutlinedButton(onClick={
                                    runCatching {current.control("torch",if(light)0.0 else 1.0);light=!light}
                                        .onFailure {Studio.status.value="Flash unavailable"}
                                }){Text(if(light)"Torch off" else "Torch on")}
                            }
                        } else if(mode==null) Text("No compatible Camera2 and AVC mode found.")
                        else {
                            Text("Connect over the same Wi-Fi or turn on USB tethering. Select the matching adapter on Windows.")
                            Button(onClick={start(list.firstOrNull{!it.front} ?: mode!!,null,false)},modifier=Modifier.fillMaxWidth()){Text("Scan QR code")}
                            OutlinedTextField(value=code,onValueChange={if(it.length<1024) Studio.scanned.value=it},
                                label={Text("Pairing code")},visualTransformation=androidx.compose.ui.text.input.PasswordVisualTransformation(),singleLine=true)
                            Box {
                                OutlinedButton(onClick={menu=true}) {Text(mode.toString())}
                                DropdownMenu(expanded=menu,onDismissRequest={menu=false}){
                                    list.forEach{choice->DropdownMenuItem(text={Text(choice.toString())},onClick={mode=choice;menu=false})}
                                }
                            }
                            Row {Text("Microphone for OBS   ");Switch(checked=mic,onCheckedChange={mic=it})}
                            val target=remember(code){runCatching{Invitation(code)}.getOrNull()}
                            if(target!=null) Button(onClick={start(mode!!,code,mic);Studio.scanned.value=""}){
                                Text("Stream to ${target.host}")
                            } else if(code.isNotBlank()) Text("Invalid invitation. Scan a fresh code.")
                        }
                    }
                }
            }
        }
    }
}



