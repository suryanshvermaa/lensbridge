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
            for(int i=0;i<150;i++){
                await Task.Delay(1000);
                if(i%5==0)Console.WriteLine($"frames={receiver.Frames}, audio={receiver.AudioBlocks}");
                if(i==10 && receiver.Frames>0)receiver.Control("bitrate",2);
                if(i>40 && receiver.Frames==0)break;
            }
            Environment.ExitCode=receiver.Frames>10?0:1;
        }catch(Exception ex){Console.WriteLine(ex.GetType());Environment.ExitCode=1;}
        finally{if(created)File.Delete(fixture);Close();}
    }
    [STAThread] static void Main(string[] args) {
        ApplicationConfiguration.Initialize();
        Application.Run(new Probe(Path.GetFullPath(args.Single())));
    }
}


