package org.lensbridge
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp

@Composable fun CaptureSize(service:StreamService){
    val camera by Studio.selected.collectAsState()
    var width by remember(camera?.id){mutableStateOf(camera?.w.toString())}
    var height by remember(camera?.id){mutableStateOf(camera?.h.toString())}
    var feedback by remember(camera?.id){mutableStateOf("")}
    Text("Capture size · rotates with phone",style=MaterialTheme.typography.titleMedium)
    Row(horizontalArrangement=Arrangement.spacedBy(8.dp)){
        OutlinedTextField(width,{width=it.filter(Char::isDigit).take(4)},Modifier.weight(1f),label={Text("Width")},singleLine=true)
        OutlinedTextField(height,{height=it.filter(Char::isDigit).take(4)},Modifier.weight(1f),label={Text("Height")},singleLine=true)
    }
    OutlinedButton(onClick={
        val w=width.toIntOrNull()?:0
        val h=height.toIntOrNull()?:0
        feedback=when{
            w<720 || h<720 || w%2!=0 || h%2!=0 -> "Use even dimensions of at least 720 px."
            runCatching{service.resize(maxOf(w,h),minOf(w,h))}.getOrDefault(false) -> "Applied · center crop"
            else -> "Size unavailable for this camera."
        }
    }){Text("Apply size")}
    if(feedback.isNotEmpty())Text(feedback)
}
