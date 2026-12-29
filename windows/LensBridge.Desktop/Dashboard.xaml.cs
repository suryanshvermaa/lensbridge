using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using System.ComponentModel;
using System.IO;
using Forms=System.Windows.Forms;

namespace LensBridge;
sealed class DashboardModel:INotifyPropertyChanged {
    public event PropertyChangedEventHandler? PropertyChanged;
    string state="Starting",stats="H.264  ·  Virtual camera output 1280 × 720 at 30 fps";
    public string State {get=>state;set{state=value;PropertyChanged?.Invoke(this,new(nameof(State)));}}
    public string Stats {get=>stats;set{stats=value;PropertyChanged?.Invoke(this,new(nameof(Stats)));}}
}
public sealed partial class Dashboard:Window {
    readonly DashboardModel model=new();
    Session? session;
    readonly Fallback fallback=new();
    readonly DispatcherTimer monitor=new(){Interval=TimeSpan.FromMilliseconds(33)};
    void Authorize(object sender,RoutedEventArgs e){
        Backup.IsEnabled=!Consent.IsOn;
        if(Consent.IsOn && Backup.SelectedItem is Windows.Devices.Enumeration.DeviceInformation d){
            fallback.Selected=d.Id;
            Indicator.Text="Fallback armed";
        }else{
            Consent.IsOn=false;
            fallback.Selected=null;
            Indicator.Text="";
        }
    }
    readonly Forms.NotifyIcon tray=new(){Text="LensBridge",Icon=new System.Drawing.Icon(Path.Combine(AppContext.BaseDirectory,"LensBridge.ico"),32,32),ContextMenuStrip=new()};
    bool exiting;
    void Overlay(object sender,RoutedEventArgs e){
        try{System.Diagnostics.Process.Start(Path.Combine(AppContext.BaseDirectory,"LensBridge.Overlay.exe"));}
        catch(Exception){model.State="Overlay unavailable. Check your installation.";}
    }
    void SetupTray(){
        void Restore(){AppWindow.Show();Activate();}
        void Menu(string label,Action action)=>tray.ContextMenuStrip!.Items.Add(label,null,(_,_)=>DispatcherQueue.TryEnqueue(()=>action()));
        Menu("Open LensBridge",Restore);
        Menu("Floating OBS monitor",()=>Overlay(this,null!));
        Menu("Pair phone",()=>{Restore();Pair(this,null!);});
        Menu("Stop",()=>Stop(this,null!));
        Menu("Exit",()=>{exiting=true;Close();});
        tray.DoubleClick+=(_,_)=>DispatcherQueue.TryEnqueue(Restore);
        tray.Visible=true;
        AppWindow.Closing+=(_,args)=>{
            if(!exiting && TrayMode.IsOn && !Environment.GetCommandLineArgs().Contains("--smoke")){args.Cancel=true;AppWindow.Hide();}
        };
    }
    public Dashboard(){
        InitializeComponent();
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory,"LensBridge.ico"));
        SetupTray();
        Root.DataContext=model;
        Network.ItemsSource=Session.Addresses;
        Network.SelectedIndex=0;
        Setting.ItemsSource=new[]{"zoom","torch","exposure","focus","autoFocus","aeLock","awbLock","stabilize","rotation","bitrate","iso","shutterUs","autoExposure","whiteBalance","mute"};
        Setting.SelectedIndex=0;
        monitor.Tick+=async (_,_)=>{
            if(session==null || (fallback.Selected==null && !fallback.Active))return;
            await fallback.Update(session,s=>Indicator.Text=s);
            if(!fallback.Active && fallback.Selected!=null)Indicator.Text="Fallback armed";
            if(fallback.Selected==null && Consent.IsOn)Consent.IsOn=false;
        };
        Closed+=async (_,_)=>{monitor.Stop();tray.Icon?.Dispose();tray.Dispose();session?.Dispose();await fallback.Stop();};
        Root.Loaded+=async (_,_)=>{
            try{
                await Preview.EnsureCoreWebView2Async();
                session??=new Session(Preview.CoreWebView2,s=>model.State=s,s=>model.Stats=s);
                if(Environment.GetCommandLineArgs().Contains("--smoke")){
                    await session.Ready.WaitAsync(TimeSpan.FromSeconds(12));
                    var result=await Preview.ExecuteScriptAsync("typeof RTCPeerConnection + ':' + memory.byteLength");
                    if(result!="\"function:33177600\"")throw new Exception(result);
#if INTEGRATION
                await Preview.ExecuteScriptAsync(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"loopback.js")));
                for(int i=0;i<100;i++){
                    await Task.Delay(200);
                    if(await Preview.ExecuteScriptAsync("dc?.readyState")=="\"open\"")session.Control("zoom",2);
                    var current=await Preview.ExecuteScriptAsync("window.testState");
                    if(current=="\"zoom\"" && session.Frames>=45 && session.AudioBlocks>=20)break;
                    if(i==99)throw new Exception($"{current} {session.Frames} frames {session.AudioBlocks} blocks {model.State} {model.Stats}");
                }
#endif
                    Close();
                    return;
                }
                Backup.ItemsSource=await Fallback.Devices();
                monitor.Start();
            }catch(Exception e){
                model.State=e.Message;
                if(Environment.GetCommandLineArgs().Contains("--smoke")){
                    File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"smoke.log"),e.ToString());
                    Environment.ExitCode=1;Close();
                }
            }
        };
    }
    void ShowCode(byte[]? bytes){
        Invitation.Visibility=bytes==null?Visibility.Collapsed:Visibility.Visible;
        Code.Source=null;
        if(bytes==null)return;
        using var stream=new MemoryStream(bytes).AsRandomAccessStream();
        var bitmap=new BitmapImage();
        bitmap.SetSource(stream);
        Code.Source=bitmap;
    }
    void RemoteChanged(object sender,RoutedEventArgs e){
        if(ObsKey==null)return;
        ObsKey.Visibility=Remote.IsOn?Visibility.Visible:Visibility.Collapsed;
        if(!Remote.IsOn){ObsKey.Password="";Stop(this,e);}
    }
    async void Pair(object sender,RoutedEventArgs e){
        if(session==null||Network.SelectedItem is not string ip){model.State="Choose a private network adapter";return;}
        session.StudioEnabled=Remote.IsOn;
        session.ObsPassword=Remote.IsOn?ObsKey.Password:"";
        await session.Connect(ip,ShowCode,async remote=>{
            var dialog=new ContentDialog{XamlRoot=Root.XamlRoot,Title="Allow phone at "+remote+"?",Content=session.StudioEnabled?"Share OBS Program, recording controls, scenes and microphone controls. Accept master recordings in Videos / LensBridge.":"Receive phone camera and optional microphone.",PrimaryButtonText="Allow",CloseButtonText="Reject"};
            return await dialog.ShowAsync()==ContentDialogResult.Primary;
        });
    }
    void Apply(object sender,RoutedEventArgs e){
        if(Setting.SelectedItem is string property && double.IsFinite(Value.Value)) session?.Control(property,Value.Value);
    }
    void Stop(object sender,RoutedEventArgs e){Consent.IsOn=false;session?.Stop();ShowCode(null);}
    void Transform(object sender,RoutedEventArgs e)=>session?.Transform(Mirror.IsOn,Flip.IsOn);
}






