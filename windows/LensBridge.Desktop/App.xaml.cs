using Microsoft.UI.Xaml;
namespace LensBridge;
public partial class App : Application {
    Window? window;
    public App(){InitializeComponent();}
    protected override void OnLaunched(LaunchActivatedEventArgs args){
        Environment.SetEnvironmentVariable("WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS","--autoplay-policy=no-user-gesture-required --disable-background-timer-throttling --disable-renderer-backgrounding");
        Environment.SetEnvironmentVariable("WEBVIEW2_USER_DATA_FOLDER",System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LensBridge","WebView"));
        window=new Dashboard();
        window.Activate();
    }
}
