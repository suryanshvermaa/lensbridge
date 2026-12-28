using LensBridge;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using System.Buffers.Binary;
using var session=new Pairing(IPAddress.Loopback,10);
using var json=JsonDocument.Parse(session.Code);
var code=json.RootElement;
int approvals=0;
var task=session.Exchange(ip=>Task.FromResult(++approvals==1),()=>Task.FromResult("v=0\r\no=offer"));
foreach(bool correct in new[]{false,true}){
    using var client=new TcpClient();
    await client.ConnectAsync(IPAddress.Loopback,code.GetProperty("port").GetInt32());
    using var stream=new SslStream(client.GetStream(),false,(_,cert,_,_)=>cert?.GetCertHashString(HashAlgorithmName.SHA256)==code.GetProperty("pin").GetString());
    await stream.AuthenticateAsClientAsync("LensBridge");
    byte[] header=new byte[]{0,0,0,32};
    await stream.WriteAsync(header);
    await stream.WriteAsync(correct?Convert.FromHexString(code.GetProperty("token").GetString()!):new byte[32]);
    if(!correct){
        if(await stream.ReadAsync(header)!=0 || approvals!=0) throw new Exception("Invalid token accepted");
        continue;
    }
    await stream.ReadExactlyAsync(header);
    var body=new byte[BinaryPrimitives.ReadInt32BigEndian(header)];
    await stream.ReadExactlyAsync(body);
    if(Encoding.UTF8.GetString(body)!="v=0\r\no=offer") throw new Exception();
    await stream.WriteAsync(header);
    await stream.WriteAsync("v=0\r\no=reply"u8.ToArray());
}
if(await task!="v=0\r\no=reply" || approvals!=1) throw new Exception();
using var expired=new Pairing(IPAddress.Loopback,1);
try {await expired.Exchange(_=>Task.FromResult(true),()=>Task.FromResult(""));throw new Exception();}
catch(OperationCanceledException){}
if(Pairing.Local(IPAddress.Parse("8.8.8.8"))) throw new Exception();
Console.WriteLine("PASS TLS pin, rejected token, approval, framing, expiry, private adapter");
