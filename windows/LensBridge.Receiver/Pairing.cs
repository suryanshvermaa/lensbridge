using System.Net;
using System.Net.Sockets;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Buffers.Binary;
using System.Text;
using System.Text.Json;

namespace LensBridge;
public sealed class Pairing : IDisposable
{
    readonly TcpListener listener;
    readonly X509Certificate2 certificate;
    readonly byte[] secret = RandomNumberGenerator.GetBytes(32);
    readonly CancellationTokenSource expiry;
    int used;
    public string Code { get; }
    public static bool Local(IPAddress address) => address.GetAddressBytes() is
        [10,_,_,_] or [192,168,_,_] or [172,>=16 and <=31,_,_] or [127,_,_,_];

    public Pairing(IPAddress address, int seconds=120)
    {
        if(!Local(address)) throw new ArgumentException("Select a private IPv4 adapter");
        using var key=ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request=new CertificateRequest("CN=LensBridge",key,HashAlgorithmName.SHA256);
        using var ephemeral=request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1),DateTimeOffset.UtcNow.AddHours(1));
        certificate=X509CertificateLoader.LoadPkcs12(ephemeral.Export(X509ContentType.Pfx),null);
        listener=new TcpListener(address,0);
        listener.Start(4);
        expiry=new(TimeSpan.FromSeconds(seconds));
        Code=JsonSerializer.Serialize(new {version=1,host=address.ToString(),port=((IPEndPoint)listener.LocalEndpoint).Port,
            pin=certificate.GetCertHashString(HashAlgorithmName.SHA256),token=Convert.ToHexString(secret)});
    }
    static async Task<byte[]> Read(Stream stream,int limit,CancellationToken ct)
    {
        byte[] length=new byte[4];
        await stream.ReadExactlyAsync(length,ct);
        int size=BinaryPrimitives.ReadInt32BigEndian(length);
        if(size<1 || size>limit) throw new InvalidDataException();
        byte[] data=new byte[size];
        await stream.ReadExactlyAsync(data,ct);
        return data;
    }
    public async Task<string> Exchange(Func<string,Task<bool>> approve, Func<Task<string>> offer)
    {
        if(Interlocked.Exchange(ref used,1)!=0) throw new InvalidOperationException();
        var ct=expiry.Token;
        try {
            while(true) {
                using var client=await listener.AcceptTcpClientAsync(ct);
                var ip=((IPEndPoint)client.Client.RemoteEndPoint!).Address;
                if(!Local(ip)) continue;
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(5000);
                using var tls=new SslStream(client.GetStream());
                try {
                    await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions{ServerCertificate=certificate},timeout.Token);
                    var token=await Read(tls,32,timeout.Token);
                    if(!CryptographicOperations.FixedTimeEquals(secret,token)) continue;
                } catch(Exception e) when(e is IOException or System.Security.Authentication.AuthenticationException or OperationCanceledException) {
                    ct.ThrowIfCancellationRequested();
                    continue;
                }
                listener.Stop();
                if(!await approve(ip.ToString()).WaitAsync(ct)) throw new OperationCanceledException();
                var sdp=Encoding.UTF8.GetBytes(await offer().WaitAsync(ct));
                byte[] header=new byte[4];
                BinaryPrimitives.WriteInt32BigEndian(header,sdp.Length);
                await tls.WriteAsync(header,ct);
                await tls.WriteAsync(sdp,ct);
                var answer=Encoding.UTF8.GetString(await Read(tls,131072,ct));
                if(!answer.StartsWith("v=0\r\n",StringComparison.Ordinal)) throw new InvalidDataException();
                return answer;
            }
        } finally {listener.Stop();}
    }
    public void Dispose(){
        expiry.Cancel();
        listener.Stop();
        certificate.Dispose();
        expiry.Dispose();
        CryptographicOperations.ZeroMemory(secret);
    }
}

