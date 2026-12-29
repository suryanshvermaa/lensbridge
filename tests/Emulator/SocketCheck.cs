using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Web.WebView2.WinForms;

static class SocketCheck{
    // Bind first or fail. This probe must never issue commands to a running OBS.
    public static async Task Check(WebView2 web){
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var ct=timeout.Token;
        using var server=new TcpListener(IPAddress.Loopback,4455);
        server.Start();
        try{
            await web.ExecuteScriptAsync("studio=new StudioLink(new RTCPeerConnection(),'test-only');studio.open()");
            using var client=await server.AcceptTcpClientAsync(ct);
            var stream=client.GetStream();
            using var reader=new StreamReader(stream,Encoding.ASCII,leaveOpen:true);
            string key="";
            while(await reader.ReadLineAsync(ct) is {Length:>0} line)
                if(line.StartsWith("Sec-WebSocket-Key:",StringComparison.OrdinalIgnoreCase))key=line.Split(':')[1].Trim();
            if(key=="")throw new InvalidDataException();
            string accept=Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key+"258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
            await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 101 Switching Protocols\r\nConnection: Upgrade\r\nUpgrade: websocket\r\nSec-WebSocket-Accept: {accept}\r\n\r\n"),ct);
            using var ws=WebSocket.CreateFromStream(stream,true,null,TimeSpan.FromSeconds(30));
            async Task Send(object msg)=>await ws.SendAsync(JsonSerializer.SerializeToUtf8Bytes(msg),WebSocketMessageType.Text,true,ct);
            async Task<JsonElement> Read(){
                var buf=new byte[4096];
                var packet=await ws.ReceiveAsync(buf,ct);
                return JsonSerializer.Deserialize<JsonElement>(buf.AsSpan(0,packet.Count)).GetProperty("d");
            }
            string Hash(string text)=>Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
            await Send(new{op=0,d=new{rpcVersion=1,authentication=new{salt="salt",challenge="challenge"}}});
            if((await Read()).GetProperty("authentication").GetString()!=Hash(Hash("test-onlysalt")+"challenge"))throw new InvalidDataException();
            await Send(new{op=2,d=new{negotiatedRpcVersion=1}});
            for(int i=0;i<3;i++){
                var d=await Read();
                string type=d.GetProperty("requestType").GetString()!;
                object response=type switch{
                    "GetSceneList"=>new{scenes=new[]{new{sceneName="Desk"}},currentProgramSceneName="Desk"},
                    "GetRecordStatus"=>new{outputActive=true,outputPaused=false,outputDuration=1234},
                    "GetInputList"=>new{inputs=Array.Empty<object>()},
                    _=>throw new InvalidDataException()
                };
                await Send(new{op=7,d=new{requestId=d.GetProperty("requestId"),requestStatus=new{result=true},responseData=response}});
            }
            for(int i=0;i<20;i++){
                if(await web.ExecuteScriptAsync("studio.state.recording && studio.state.scene==='Desk'")=="true"){
                    Console.WriteLine("PASS WebView loopback handshake, challenge and OBS response correlation");return;
                }
                await Task.Delay(100,ct);
            }
            throw new Exception("Studio state unavailable");
        }finally{await web.ExecuteScriptAsync("studio?.close();studio=null");}
    }
}
