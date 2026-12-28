using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using System.ComponentModel;
using System.IO;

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
    public Dashboard(){
        InitializeComponent();
        Root.DataContext=model;
        Network.ItemsSource=Session.Addresses;
        Network.SelectedIndex=0;
        Setting.ItemsSource=new[]{"zoom","torch","exposure","focus","autoFocus","aeLock","awbLock","stabilize","rotation","bitrate"};
        Setting.SelectedIndex=0;
        Closed+=(_,_)=>session?.Dispose();
        Root.Loaded+=async (_,_)=>{
            try{
                await Preview.EnsureCoreWebView2Async();
                session??=new Session(Preview.CoreWebView2,s=>model.State=s,s=>model.Stats=s);
            }catch(Exception e){model.State=e.Message;}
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
    async void Pair(object sender,RoutedEventArgs e){
        if(session==null||Network.SelectedItem is not string ip){model.State="Choose a private network adapter";return;}
        await session.Connect(ip,ShowCode,async remote=>{
            var dialog=new ContentDialog{XamlRoot=Root.XamlRoot,Title="Allow phone at "+remote+"?",PrimaryButtonText="Allow",CloseButtonText="Reject"};
            return await dialog.ShowAsync()==ContentDialogResult.Primary;
        });
    }
    void Apply(object sender,RoutedEventArgs e){
        if(Setting.SelectedItem is string property && double.IsFinite(Value.Value)) session?.Control(property,Value.Value);
    }
    void Stop(object sender,RoutedEventArgs e){session?.Stop();ShowCode(null);}
    void Transform(object sender,RoutedEventArgs e)=>session?.Transform(Mirror.IsOn,Flip.IsOn);
}
