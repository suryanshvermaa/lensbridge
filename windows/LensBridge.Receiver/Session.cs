using System;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using QRCoder;
using System.IO;

#if WINDOWS10_0_26100_0_OR_GREATER
using WinRT;
#endif
namespace LensBridge;
sealed class Session:IDisposable
{
    [DllImport("Bridge.dll")] static extern int publish(IntPtr ptr,int width,int height,int bytes);
    [DllImport("Bridge.dll")] static extern int audio(byte[] data,int size);
    const string Origin="https://app.lensbridge.invalid/";
    const int Capacity=3840*2160*4;
    readonly CoreWebView2 web;
#if WINDOWS10_0_26100_0_OR_GREATER
    [ComImport, Guid("5b0d3235-4dba-4d44-865e-8f1d0e4fd04d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMemoryBufferByteAccess {void GetBuffer(out IntPtr ptr,out uint capacity);}
    readonly Windows.Foundation.IMemoryBufferReference reference;
    readonly IntPtr pixels;
#else
    IntPtr pixels=>buffer.Buffer;
#endif
    readonly CoreWebView2SharedBuffer buffer;
    readonly ProgramFeed feed=new();
#if EMULATOR_TEST
    public static string RecoveryDirectory=>Path.Combine(AppContext.BaseDirectory,"TestMasters");
#else
    public static string RecoveryDirectory=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),"LensBridge");
#endif
    RecoveryStore? store;
    async void Receive(JsonElement message){
        var target=store;
        if(target==null || !StudioEnabled)return;
        string name="";
        long? offset;
        try{
            name=message.GetProperty("name").GetString()!;
            offset=await target.Receive(message);
        }catch(Exception){
            target.Dispose();offset=-1;
            if(store==target)status("Master transfer failed. Check storage and resume from phone.");
        }
        if(store==target && offset.HasValue && !disposed)Send(new{type="recovery",name,offset});
    }
    [StructLayout(LayoutKind.Sequential)]struct InputTime{public uint size,tick;}
    [DllImport("user32")]static extern bool GetLastInputInfo(ref InputTime info);
    [DllImport("kernel32")]static extern uint GetTickCount();
    static uint Idle(){
        InputTime info=new(){size=8};
        return GetLastInputInfo(ref info)?unchecked(GetTickCount()-info.tick):uint.MaxValue;
    }
    CoreWebView2SharedBuffer? monitor;
    public bool StudioEnabled {get;set;}
    public string ObsPassword {get;set;}="";
    readonly Action<string> status,stats;
    readonly TaskCompletionSource<bool> ready=new(TaskCreationOptions.RunContinuationsAsynchronously);
    TaskCompletionSource<string>? offer;
    Pairing? pair;
    string phoneStats="";
    bool disposed;
    public long LastVideo {get;private set;} = Environment.TickCount64;
    public unsafe void PublishFallback(byte[] pixels,int w,int h){
        if(disposed || pixels.Length!=w*h*4)return;
        fixed(byte* ptr=pixels)publish((IntPtr)ptr,w,h,pixels.Length);
    }
    public int Frames {get; private set;}
#if EMULATOR_TEST
    readonly bool decodeOnly=Environment.GetEnvironmentVariable("LB_DECODE_ONLY")=="1";
#endif
    public int AudioBlocks {get; private set;}
    public static string[] Addresses => NetworkInterface.GetAllNetworkInterfaces()
        .Where(x=>x.OperationalStatus==OperationalStatus.Up)
        .OrderByDescending(x=>x.GetIPProperties().GatewayAddresses.Any(g=>g.Address.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork))
        .ThenByDescending(x=>x.NetworkInterfaceType==NetworkInterfaceType.Wireless80211)
        .SelectMany(x=>x.GetIPProperties().UnicastAddresses)
        .Select(x=>x.Address).Where(x=>Pairing.Local(x)&&!IPAddress.IsLoopback(x))
        .Select(x=>x.ToString()).Distinct().ToArray();

    public Session(CoreWebView2 browser,Action<string> status,Action<string> stats){
        web=browser;
        this.status=status;this.stats=stats;
        web.Settings.AreDefaultContextMenusEnabled=false;
        web.Settings.AreDevToolsEnabled=false;
        web.Settings.IsStatusBarEnabled=false;
        web.SetVirtualHostNameToFolderMapping("app.lensbridge.invalid",Path.Combine(AppContext.BaseDirectory,"web"),CoreWebView2HostResourceAccessKind.Deny);
        web.NavigationStarting+=(_,e)=>e.Cancel=e.Uri!=Origin+"receiver.html";
        web.NewWindowRequested+=(_,e)=>e.Handled=true;
        web.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
        buffer=web.Environment.CreateSharedBuffer(Capacity);
#if WINDOWS10_0_26100_0_OR_GREATER
        reference=buffer.Buffer;
        reference.As<IMemoryBufferByteAccess>().GetBuffer(out pixels,out var capacity);
        if(capacity<Capacity)throw new InvalidOperationException("Small shared buffer");
#endif
        web.NavigationCompleted+=(_,e)=>{
            if(disposed)return;
            if(e.IsSuccess) web.PostSharedBufferToScript(buffer,CoreWebView2SharedBufferAccess.ReadWrite,"{}");
            else status("Receiver failed to load. Check WebView2.");
        };
        web.WebMessageReceived+=(_,e)=>{
            if(disposed||e.Source!=Origin+"receiver.html")return;
            try{Handle(e.WebMessageAsJson);}
            catch(Exception ex){status("Receiver error · "+ex.GetType().Name);}
        };
        web.Navigate(Origin+"receiver.html");
    }
    void Send(object message)=>web.PostWebMessageAsJson(JsonSerializer.Serialize(message));
    void Handle(string message){
        if(message.Length>150000)return;
        using var doc=JsonDocument.Parse(message);
        var m=doc.RootElement;
        string S(string name)=>m.GetProperty(name).GetString()!;
        switch(S("type")){
            case "recovery":Receive(m.GetProperty("payload").Clone());break;
            case "timeline":store?.Log(m.GetProperty("payload"));break;
            case "poll":
                if(!StudioEnabled || monitor==null)break;
                if(feed.Read()){
#if WINDOWS10_0_26100_0_OR_GREATER
                    using var reference=monitor.Buffer;
                    reference.As<IMemoryBufferByteAccess>().GetBuffer(out var ptr,out var capacity);
                    if(capacity<feed.Width*feed.Height*4)break;
                    Marshal.Copy(feed.Pixels,0,ptr,feed.Width*feed.Height*4);
#else
                    Marshal.Copy(feed.Pixels,0,monitor.Buffer,feed.Width*feed.Height*4);
#endif
                    Send(new{type="program",w=feed.Width,h=feed.Height,left=feed.Left,right=feed.Right,idle=Idle()});
                }else Send(new{type="program",w=0,live=feed.Fresh});
                break;
            case "ready":ready.TrySetResult(true);status("Receiver ready");break;
            case "offer":offer?.TrySetResult(S("sdp"));break;
            case "state":status(S("text"));break;
            case "error":status(S("text"));offer?.TrySetException(new InvalidOperationException());break;
            case "stats":stats(phoneStats+"Decoded · "+S("text"));break;
            case "response":
                using(var reply=JsonDocument.Parse(S("text"))){
                    var root=reply.RootElement;
                    if(root.GetProperty("version").GetInt32()!=1)break;
                    if(root.GetProperty("type").GetString()=="camera.stats"){
                        var text=root.GetProperty("text").GetString();
                        if(text?.Length<160)phoneStats=text+"\n";
                    }else if(root.GetProperty("type").GetString()=="camera.control.result")
                        status(root.GetProperty("success").GetBoolean()?"Request accepted · "+root.GetProperty("appliedValue").ToString():"Unsupported setting or value");
                }
                break;
            case "frame":
                try{
                    int w=m.GetProperty("w").GetInt32(),h=m.GetProperty("h").GetInt32();
#if EMULATOR_TEST
                    if(decodeOnly){
                        if(w>0 && h>0 && (long)w*h<=Capacity/4)Frames++;
                        break;
                    }
#endif
                    if(w is >0 and <=3840 && h is >0 and <=3840 && w*h*4<=Capacity)
                        if(publish(pixels,w,h,w*h*4)==0)status("Frame dropped");else {Frames++;LastVideo=Environment.TickCount64;}
                } finally{Send(new{type="ack"});}
                break;
            case "pcm":
#if EMULATOR_TEST
                if(decodeOnly)break;
#endif
                var data=Convert.FromBase64String(S("bytes"));
                if(data.Length==4096 && audio(data,data.Length)!=0)AudioBlocks++;
                break;
        }
    }
    public Task Ready=>ready.Task;
    public async Task Connect(string address,Action<byte[]?> show,Func<string,Task<bool>> approve){
        Stop();
        Pairing? current=null;
        try{
            await ready.Task.WaitAsync(TimeSpan.FromSeconds(10));
            if(disposed)return;
#if EMULATOR_TEST
            // The Android emulator routes 10.0.2.2 to the host's loopback.
            current=pair=new Pairing(IPAddress.Loopback,300);
            string code=current.Code.Replace("127.0.0.1","10.0.2.2");
#else
            current=pair=new Pairing(IPAddress.Parse(address));
            string code=current.Code;
            status("Scan within two minutes");
#endif
            show(PngByteQRCodeHelper.GetQRCode(code,QRCodeGenerator.ECCLevel.M,7));
            IPAddress? phone=null;
            var answer=await current.Exchange(async remote=>{
                if(!await approve(remote))return false;
                phone=IPAddress.Parse(remote);
                return true;
            },async ()=>{
                offer=new(TaskCreationOptions.RunContinuationsAsynchronously);
                if(StudioEnabled)store=new RecoveryStore(RecoveryDirectory);
                if(StudioEnabled && monitor==null){
                    monitor=web.Environment.CreateSharedBuffer(640*640*4);
                    web.PostSharedBufferToScript(monitor,CoreWebView2SharedBufferAccess.ReadOnly,"{\"program\":true}");
                }
                Send(new{type="offer",studio=StudioEnabled,password=ObsPassword});
                var sdp=await offer.Task;
#if EMULATOR_TEST
                address=Addresses.First();
                Console.WriteLine($"mDNS={sdp.Contains(".local")} private adapter={address}");
#endif
                return LocalOffer.WithAdapter(sdp,IPAddress.Parse(address));
            });
            // A tethering phone may advertise only its upstream interface.
            // Also try its host UDP ports on the approved TLS peer address.
            if(pair==current && phone!=null)
                Send(new{type="answer",sdp=LocalOffer.WithAdapter(answer,phone,fromPhone:true)});
        }catch(Exception ex){
            if(!disposed && pair==current){
                status("Pairing ended · "+ex.GetType().Name+". Check adapter and firewall.");
                Send(new{type="stop"});
            }
        }finally{
            if(!disposed && current==pair){show(null);pair=null;current?.Dispose();}
        }
    }
    public void Control(string property,double value)=>Send(new{version=1,type="camera.control",
        requestId=Guid.NewGuid().ToString("N"),payload=new{property,value}});
    public void Transform(bool mirror,bool flip)=>Send(new{type="transform",mirror,flip});
    public void Stop(){
        var old=pair;pair=null;
        old?.Dispose();
        offer?.TrySetCanceled();
        offer=null;
        feed.Dispose();
        store?.Dispose();store=null;
        if(ready.Task.IsCompletedSuccessfully) Send(new{type="stop"});
        phoneStats="";status("Stopped");stats("");
    }
    public void Dispose(){
        if(disposed)return;
        disposed=true;
        Stop();
#if WINDOWS10_0_26100_0_OR_GREATER
        reference.Dispose();
#endif
        buffer.Dispose();
        monitor?.Dispose();
    }
}






