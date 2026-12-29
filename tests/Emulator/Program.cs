using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;
using LensBridge;

class Probe:Form {
    readonly WebView2 web=new(){Dock=DockStyle.Fill};
    readonly string fixture;
    bool created;
    Probe(string file){fixture=file;Controls.Add(web);}
    protected override async void OnShown(EventArgs e){
        base.OnShown(e);
        try {
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(AppContext.BaseDirectory,"testprofile"),
                new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required --disable-background-timer-throttling --disable-renderer-backgrounding"));
            await web.EnsureCoreWebView2Async(env);
            using var receiver=new Session(web.CoreWebView2,Console.WriteLine,Console.WriteLine);
            await receiver.Ready.WaitAsync(TimeSpan.FromSeconds(15));
            if(Path.GetFileName(fixture)=="socket-check"){await SocketCheck.Check(web);return;}
            if(Path.GetFileName(fixture)=="style-check"){
                var result=await web.ExecuteScriptAsync("""
                (()=>{
                 try{
                  const source=document.createElement('canvas')
                  source.width=640;source.height=360
                  const g=source.getContext('2d')
                  g.fillStyle='red';g.fillRect(0,0,640,360)
                  g.fillStyle='blue';g.fillRect(140,0,360,360)
                  const pixel=(x,y)=>Array.from(new Uint8Array(memory,(y*360+x)*4,4))
                  for(const shape of ['Circle','Rounded','Oval','Square','Hexagon']){
                   control('shape').value=shape;control('shape').onchange()
                   control('sizing').value='custom'
                   control('pixelWidth').value=360;control('pixelHeight').value=360
                   stylePanel.applySize()
                   draw(source,...stylePanel.dimensions(640,360),640,360)
                   if(pixel(0,0)[3]!== (shape==='Square'?255:0))return shape+' alpha'
                   if(pixel(180,180)[0]!==255 || pixel(48,180)[0]!==255)return shape+' crop'
                  }
                  control('resetStyle').click()
                  control('sizing').value='custom'
                  control('pixelWidth').value=3840;control('pixelHeight').value=3840
                  stylePanel.applySize()
                  if(stylePanel.custom)return 'size validation'
                  control('backdrop').value='Chroma';stylePanel.configure()
                  g.fillStyle='#00ff00';g.fillRect(0,0,300,360)
                  draw(source,640,360)
                  if(new Uint8Array(memory)[3]!==0||new Uint8Array(memory)[400*4+3]!==255)return 'chroma'
                  control('backdrop').value='Green';stylePanel.configure()
                  draw(source,640,360)
                  window.greenCheck=()=>{if(stylePanel.local.failed)return 'failed'
                   if(!stylePanel.local.probability)return 'waiting'
                   draw(source,640,360)
                   const p=new Uint8Array(memory,400*4,4)
                   return p[1]>240 && p[0]<15 && p[2]<15?'PASS':'background'
                  }
                  return 'ready'
                 }catch(e){return String(e)}
                })()
                """);
                Console.WriteLine(result);
                if(result!="\"ready\"")throw new Exception("Style checks failed");
                for(int i=0;i<80;i++){
                    await Task.Delay(200);
                    result=await web.ExecuteScriptAsync("window.greenCheck()");
                    if(result=="\"waiting\"")continue;
                    Console.WriteLine(result);
                    if(result=="\"PASS\"")return;
                    break;
                }
                throw new Exception("Local background failed");
            }
            if(Path.GetFileName(fixture)=="obs-read-check"){
                // Test the packaged Studio client against an explicitly selected
                // local OBS instance. Never log the credential or scene names.
                var password=System.Text.Json.JsonSerializer.Serialize(
                    Environment.GetEnvironmentVariable("LB_TEST_OBS_PASSWORD")??throw new InvalidOperationException());
                Environment.SetEnvironmentVariable("LB_TEST_OBS_PASSWORD",null);
                await web.ExecuteScriptAsync($"studio=new StudioLink(new RTCPeerConnection(),{password});studio.open()");
                try{
                    for(int i=0;i<50;i++){
                        await Task.Delay(200);
                        if(await web.ExecuteScriptAsync("Boolean(studio.ready && studio.state.scenes.includes(studio.state.scene) && Number.isFinite(studio.state.elapsed))")=="true"){
                            Console.WriteLine("PASS authenticated live OBS scene list and recording status");
                            return;
                        }
                    }
                    throw new TimeoutException();
                }finally{await web.ExecuteScriptAsync("studio.close();studio=null");}
            }
            if(Path.GetFileName(fixture)=="vision-check"){
                await web.ExecuteScriptAsync("""
                window.result='pending'
                const fx=new Effects({state:{}})
                fx.fail=e=>window.result=String(e)
                fx.observe=({mask,landmarks})=>window.result=mask.length===65536 && Array.isArray(landmarks)?'PASS':'invalid output'
                fx.configure({mode:'Blur',edge:3,blur:12,cut:.5})
                canvas.width=640;canvas.height=360;ctx.fillStyle='#00ff00';ctx.fillRect(0,0,640,360)
                fx.paint(ctx,640,360)
                """);
                for(int i=0;i<150;i++){
                    await Task.Delay(200);
                    var result=await web.ExecuteScriptAsync("window.result");
                    if(result=="\"pending\"")continue;
                    Console.WriteLine(result);
                    if(result=="\"PASS\"")return;
                    break;
                }
                throw new Exception("Vision check failed");
            }
            receiver.StudioEnabled=Environment.GetEnvironmentVariable("LB_STUDIO_TEST")=="1";
            await receiver.Connect("127.0.0.1",bytes=>{
                if(bytes==null)return;
                using var qr=Image.FromStream(new MemoryStream(bytes));
                using var board=new Bitmap(1280,720);
                using var g=Graphics.FromImage(board);
                g.Clear(Color.White);
                g.DrawImage(qr,205,205,310,310);
                using var file=new FileStream(fixture,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                created=true;
                board.Save(file,System.Drawing.Imaging.ImageFormat.Png);
                Console.WriteLine("Fixture ready");
            },remote=>Task.FromResult(remote=="127.0.0.1"));
            for(int i=0;i<(receiver.StudioEnabled?420:150);i++){
                await Task.Delay(1000);
                if(i%5==0)Console.WriteLine($"frames={receiver.Frames}, audio={receiver.AudioBlocks}");
                if(receiver.StudioEnabled && i%10==0)Console.WriteLine(await web.ExecuteScriptAsync("JSON.stringify([studio?.state.live,studio?.state.obs,studio?.state.message,studio?.best])"));
                if(i==10 && receiver.Frames>0)receiver.Control("bitrate",2);
                if(i>40 && receiver.Frames==0)break;
            }
            Environment.ExitCode=receiver.Frames>10?0:1;
        }catch(Exception ex){Console.WriteLine(ex.GetType());Environment.ExitCode=1;}
        finally{if(created)File.Delete(fixture);Close();}
    }
    [STAThread] static void Main(string[] args) {
        if(args is ["feed-check"]){
            CheckRestart();
            return;
        }
        ApplicationConfiguration.Initialize();
        Application.Run(new Probe(Path.GetFullPath(args.Single())));
    }
    [System.Runtime.InteropServices.DllImport("kernel32")] static extern long GetTickCount64();
    static void CheckRestart(){
        var key=@"Local\LensBridge.Test."+Guid.NewGuid();
        using var feed=new ProgramFeed(key,key+".lock");
        foreach(var delay in new[]{0,100,2500}){
            Thread.Sleep(delay);
            using var mutex=new Mutex(false,key+".lock");
            using var file=System.IO.MemoryMappedFiles.MemoryMappedFile.CreateOrOpen(key,32+640*640*4);
            using var data=file.CreateViewAccessor();
            data.Write(24,640);data.Write(28,360);
            data.Write(32,(byte)(delay%255));
            data.Write(8,GetTickCount64());
            if(!feed.Read()||feed.Pixels[0]!=delay%255||data.ReadInt64(0)==0)
                throw new Exception("Lost Program after producer restart");
        }
        Console.WriteLine("PASS Program feed survives immediate and delayed OBS restarts");
    }
}


