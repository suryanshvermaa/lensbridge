package org.lensbridge
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.material3.*
import androidx.compose.runtime.*

@Composable fun BackgroundPanel(s:StreamService,visible:Boolean){
    var mode by remember{mutableStateOf("Original")}
    var color by remember{mutableStateOf("#20324c")}
    var blur by remember{mutableFloatStateOf(14f)}
    var edge by remember{mutableFloatStateOf(2f)}
    var cut by remember{mutableFloatStateOf(.5f)}
    val picker=rememberLauncherForActivityResult(ActivityResultContracts.OpenDocument()){uri->
        if(uri!=null){mode="Media";s.background(uri)}
    }
    LaunchedEffect(mode,color,blur,edge,cut){
        kotlinx.coroutines.delay(60)
        s.command("background"){
            put("mode",mode);put("blur",blur.toDouble());put("edge",edge.toDouble())
            put("cut",cut.toDouble());put("color",color)
        }
    }
    if(!visible)return
    Choice("Background · $mode",listOf("Original","Transparent","Blur","Green","Chroma","Solid","Media")){mode=it}
    if(mode=="Solid"){
        val colors=mapOf("Midnight" to "#20324c","Paper" to "#f7f4ee","Forest" to "#124334","Plum" to "#56104c")
        Choice("Color presets",colors.keys.toList()){color=colors.getValue(it)}
        OutlinedTextField(color,{color=it.take(7)},label={Text("Hex color")},singleLine=true)
    }
    if(mode=="Media")OutlinedButton(onClick={picker.launch(arrayOf("image/*","video/*"))}){Text("Choose photo or clip · 32 MB")}
    if(mode=="Blur"){
        Text("Blur · "+blur.toInt())
        Slider(blur,{blur=it},valueRange=1f..40f)
    }
    if(mode!="Original"){
        Text("Edge softness")
        Slider(edge,{edge=it},valueRange=0f..15f)
        Text(if(mode=="Chroma")"Green threshold" else "Subject threshold")
        Slider(cut,{cut=it},valueRange=.05f.. .95f)
    }
    Text("Processed on Windows. Check the Program view for the result.")
}
