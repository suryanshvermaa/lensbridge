package org.lensbridge
import androidx.compose.material3.*
import androidx.compose.runtime.*
import org.json.JSONObject

@Composable fun DirectorPanel(s:StreamService,state:JSONObject,visible:Boolean){
    val scenes=state.names("scenes")
    val defaults=mapOf("Writing" to "Desk camera","Speaking" to "Face camera","Demo" to "Screen","Showing" to "Product","Away" to "Privacy")
    var mode by remember{mutableStateOf("Manual")}
    var threshold by remember{mutableFloatStateOf(.8f)}
    var cooldown by remember{mutableFloatStateOf(8f)}
    val rules=remember{mutableStateMapOf<String,String>()}
    val mapping=defaults.mapValues{(key,value)->rules[key]?:scenes.firstOrNull{it.equals(value,true)}.orEmpty()}
    LaunchedEffect(mode,threshold,cooldown,mapping){
        kotlinx.coroutines.delay(100)
        s.command("director"){
            put("mode",mode);put("rules",JSONObject(mapping))
            put("threshold",threshold.toDouble());put("cooldown",cooldown.toDouble())
        }
    }
    val suggestion=state.optString("suggestion")
    if(suggestion.isNotEmpty()) Button(onClick={s.command("scene"){put("name",suggestion)}}){Text("Switch to $suggestion")}
    if(!visible)return
    Text(state.optString("activity","Manual"))
    Choice("Director · $mode",listOf("Manual","Suggest","Automatic")){mode=it}
    Text("Test in Suggest first. Away detection can miss people. Use a manual privacy scene for sensitive content.")
    mapping.forEach{(activity,scene)->
        Choice(activity+" → "+scene.ifEmpty{"Off"},listOf("Off")+scenes){rules[activity]=if(it=="Off")"" else it}
    }
    Text("Threshold · "+(threshold*100).toInt()+"%")
    Slider(threshold,{threshold=it},valueRange=.5f..1f)
    Text("Cooldown and manual override · "+cooldown.toInt()+" s")
    Slider(cooldown,{cooldown=it},valueRange=2f..60f,steps=57)
}
