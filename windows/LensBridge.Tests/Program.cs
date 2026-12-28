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
const string host="a=candidate:1 1 udp 2122260223 host.local 56001 typ host generation 0\r\n";
const string other="a=candidate:2 1 tcp 1500000000 other.local 9 typ host tcptype active\r\n";
const string end="a=end-of-candidates\r\n";
var sdp=host+other+end;
var numeric=LocalOffer.WithAdapter(sdp,IPAddress.Parse("192.168.1.8"));
if(numeric!=host+host.Replace("host.local","192.168.1.8").Replace("candidate:1","candidate:LB1")+other+end)
    throw new Exception("Bad UDP candidate");
foreach(var ip in new[]{IPAddress.Loopback,IPAddress.Parse("8.8.8.8"),IPAddress.IPv6Loopback})
    if(LocalOffer.WithAdapter(sdp,ip)!=sdp)throw new Exception("Unexpected candidate");
Console.WriteLine("PASS private UDP ICE alternative and preservation of original candidates");
var upstream=host.Replace("host.local","100.64.1.2");
var hotspot=IPAddress.Parse("10.245.104.108");
var expected=upstream+host.Replace("host.local",hotspot.ToString()).Replace("candidate:1","candidate:LB1")+other+end;
if(LocalOffer.WithAdapter(upstream+other+end,hotspot,true)!=expected ||
   LocalOffer.WithAdapter(upstream,hotspot)!=upstream ||
   LocalOffer.WithAdapter(upstream,IPAddress.Loopback,true)!=upstream ||
   LocalOffer.WithAdapter(upstream,IPAddress.Parse("8.8.8.8"),true)!=upstream)
    throw new Exception("Incorrect tethered phone candidate");
Console.WriteLine("PASS hotspot UDP alternative restricted to approved private peer");
