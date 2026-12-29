package org.lensbridge

import android.util.Base64
import java.io.File
import java.io.RandomAccessFile
import java.security.MessageDigest
import kotlinx.coroutines.*
import kotlinx.coroutines.channels.Channel
import org.json.JSONObject

class Recovery(private val peer:Transport,private val progress:(String)->Unit){
    val replies=Channel<JSONObject>(16)
    private suspend fun send(json:JSONObject)=withTimeout(20000){
        json.put("type","recovery")
        while(!withContext(Dispatchers.Main){peer.send(json)})delay(15)
    }
    private suspend fun reply(name:String):Long=withTimeout(60000){
        val response=replies.receive()
        check(response.getString("name")==name)
        val offset=response.getLong("offset")
        check(offset>=0)
        offset
    }
    suspend fun upload(file:File)=withContext(Dispatchers.IO){
        val name=file.name
        val length=file.length()
        progress("Checking local master…")
        val md=MessageDigest.getInstance("SHA-256")
        val buffer=ByteArray(32768)
        file.inputStream().use{stream->
            while(true){
                ensureActive()
                val n=stream.read(buffer)
                if(n<0)break
                md.update(buffer,0,n)
            }
        }
        val hash=md.digest().joinToString(""){"%02x".format(it)}
        send(JSONObject().put("name",name).put("size",length).put("hash",hash))
        var offset=reply(name)
        require(offset<=length)
        RandomAccessFile(file,"r").use{src->
            src.seek(offset)
            while(offset<length){
                val end=minOf(length,offset+262144)
                while(offset<end){
                    val count=minOf(buffer.size.toLong(),end-offset).toInt()
                    src.readFully(buffer,0,count)
                    val data=Base64.encodeToString(buffer,0,count,Base64.NO_WRAP)
                    send(JSONObject().put("name",name).put("at",offset).put("data",data).put("ack",offset+count==end))
                    offset+=count
                }
                check(reply(name)==offset)
                progress("Recovering "+file.extension+" · "+offset*100/length+"%")
            }
        }
    }
}
