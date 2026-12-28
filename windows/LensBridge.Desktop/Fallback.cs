using Windows.Devices.Enumeration;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;
using Windows.Media.MediaProperties;
using Windows.Graphics.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;

namespace LensBridge;

// All state transitions run on the UI dispatcher. No persistent consent.
sealed class Fallback {
    MediaCapture? camera;
    MediaFrameReader? reader;
    byte[] pixels=[];
    readonly SemaphoreSlim gate=new(1);
    public string? Selected {get;set;}
    public bool Active=>camera!=null;
    public static async Task<DeviceInformation[]> Devices(){
        var devices=await DeviceInformation.FindAllAsync(DeviceClass.VideoCapture);
        return devices.Where(d=>d.Id.StartsWith(@"\\?\usb#",StringComparison.OrdinalIgnoreCase)
            && !d.Name.Contains("LensBridge",StringComparison.OrdinalIgnoreCase)).ToArray();
    }
    public async Task Update(Session session,Action<string> notify){
        if(!await gate.WaitAsync(0))return;
        try{
            var selected=Selected;
            if(selected==null || Environment.TickCount64-session.LastVideo<1200){
                await Release();
                return;
            }
            if(camera==null){
                if(!(await Devices()).Any(d=>d.Id==selected)||Selected!=selected)return;
                notify("Physical camera starting");
                camera=new MediaCapture();
                await camera.InitializeAsync(new MediaCaptureInitializationSettings{
                    VideoDeviceId=selected,StreamingCaptureMode=StreamingCaptureMode.Video,
                    MemoryPreference=MediaCaptureMemoryPreference.Cpu,SharingMode=MediaCaptureSharingMode.SharedReadOnly
                });
                var color=camera.FrameSources.Values.First(f=>f.Info.SourceKind==MediaFrameSourceKind.Color);
                reader=await camera.CreateFrameReaderAsync(color,MediaEncodingSubtypes.Bgra8);
                reader.AcquisitionMode=MediaFrameReaderAcquisitionMode.Realtime;
                if(await reader.StartAsync()!=MediaFrameReaderStartStatus.Success)throw new InvalidOperationException();
                notify("Physical camera active");
            }
            if(Selected!=selected || Environment.TickCount64-session.LastVideo<1200){await Release();return;}
            using var frame=reader?.TryAcquireLatestFrame();
            using var bitmap=frame?.VideoMediaFrame?.SoftwareBitmap;
            if(bitmap==null || bitmap.BitmapPixelFormat!=BitmapPixelFormat.Bgra8)return;
            int w=bitmap.PixelWidth,h=bitmap.PixelHeight;
            if(w<=0||h<=0||w>3840||h>3840||w*h>3840*2160)return;
            if(pixels.Length!=w*h*4)pixels=new byte[w*h*4];
            bitmap.CopyToBuffer(pixels.AsBuffer());
            session.PublishFallback(pixels,w,h);
        } catch(Exception ex){
            Selected=null;
            await Release();
            notify("Fallback stopped · "+ex.GetType().Name);
        }finally{gate.Release();}
    }
    async Task Release(){
        try{if(reader!=null)await reader.StopAsync();}
        catch(Exception){ /* Device removed while stopping. */ }
        finally{reader?.Dispose();camera?.Dispose();reader=null;camera=null;}
    }
    public async Task Stop(){
        Selected=null;
        await gate.WaitAsync();
        try{await Release();}finally{gate.Release();}
    }
}
