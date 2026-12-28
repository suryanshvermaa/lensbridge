using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;
namespace LensBridge;
class Dashboard:Form {
    readonly WebView2 web=new(){Dock=DockStyle.Fill};
    readonly PictureBox qr=new(){Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,Visible=false};
    readonly ComboBox adapters=new(){Width=225,DropDownStyle=ComboBoxStyle.DropDownList};
    readonly Label state=new(){Width=235,Height=88,Text="Starting receiver…"};
    readonly Label stats=new(){Dock=DockStyle.Bottom,Height=40,TextAlign=ContentAlignment.MiddleLeft};
    readonly NotifyIcon tray=new(){Icon=new Icon(Path.Combine(AppContext.BaseDirectory,"LensBridge.ico"),32,32),Text="LensBridge",ContextMenuStrip=new()};
    readonly CheckBox background=new(){Text="Close to tray",AutoSize=true};
    Session? session;
    bool exiting;
    public Dashboard(){
        Icon=tray.Icon; Text="LensBridge"; Width=1110;Height=740;MinimumSize=new(820,660);
        BackColor=Color.FromArgb(14,21,31);ForeColor=Color.White;Font=new Font("Segoe UI",10);
        var side=new FlowLayoutPanel{Dock=DockStyle.Right,Width=270,Padding=new(12),AutoScroll=true,
            BackColor=Color.FromArgb(23,33,47),FlowDirection=FlowDirection.TopDown,WrapContents=false};
        Controls.Add(web);Controls.Add(qr);Controls.Add(stats);Controls.Add(side);
        side.Controls.Add(new Label{Text="LensBridge",AutoSize=true,Font=new Font("Segoe UI",21,FontStyle.Bold)});
        side.Controls.Add(state);
        adapters.Items.AddRange(Session.Addresses);
        if(adapters.Items.Count>0)adapters.SelectedIndex=0;
        side.Controls.Add(adapters);
        void Button(string label,Action click){
            var button=new Button{Text=label,FlatStyle=FlatStyle.Flat,Width=225,Height=36,ForeColor=Color.FromArgb(112,222,250)};
            button.Click+=(_,_)=>click();side.Controls.Add(button);
        }
        void ShowCode(byte[]? bytes){
            qr.Image?.Dispose();qr.Image=null;
            if(bytes!=null){using var stream=new MemoryStream(bytes);using var img=Image.FromStream(stream);qr.Image=new Bitmap(img);}
            qr.Visible=bytes!=null;
            if(qr.Visible)qr.BringToFront();
        }
        async void Pair(){
            if(session==null||adapters.SelectedItem is not string ip){state.Text="Choose a private network adapter";return;}
            await session.Connect(ip,ShowCode,remote=>Task.FromResult(MessageBox.Show(this,"Allow phone at "+remote+"?","Confirm pairing",MessageBoxButtons.YesNo)==DialogResult.Yes));
        }
        void Stop(){session?.Stop();ShowCode(null);}
        Button("Pair phone",Pair);Button("Stop",Stop);
        var controls=new ComboBox{Width=225,DropDownStyle=ComboBoxStyle.DropDownList};
        controls.Items.AddRange(["zoom","torch","exposure","focus","autoFocus","awbLock","aeLock","stabilize","rotation","bitrate","iso","shutterUs","autoExposure","whiteBalance","mute"]);
        controls.SelectedIndex=0;
        var value=new NumericUpDown{Width=225,DecimalPlaces=1,Minimum=-100,Maximum=1000000,Value=1};
        side.Controls.Add(controls);side.Controls.Add(value);
        Button("Apply control",()=>session?.Control((string)controls.SelectedItem!,(double)value.Value));
        var mirror=new CheckBox{Text="Mirror",AutoSize=true};
        var flip=new CheckBox{Text="Flip vertically",AutoSize=true};
        mirror.CheckedChanged+=(_,_)=>session?.Transform(mirror.Checked,flip.Checked);
        flip.CheckedChanged+=(_,_)=>session?.Transform(mirror.Checked,flip.Checked);
        side.Controls.AddRange([mirror,flip,background]);
        void Restore(){Show();WindowState=FormWindowState.Normal;Activate();}
        tray.DoubleClick+=(_,_)=>Restore();
        tray.ContextMenuStrip!.Items.Add("Open LensBridge",null,(_,_)=>Restore());
        tray.ContextMenuStrip.Items.Add("Pair phone",null,(_,_)=>{Restore();Pair();});
        tray.ContextMenuStrip.Items.Add("Stop",null,(_,_)=>Stop());
        tray.ContextMenuStrip.Items.Add("Exit",null,(_,_)=>{exiting=true;Close();});
        tray.Visible=true;
        FormClosing+=(_,e)=>{
            if(!exiting && background.Checked && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();return;}
            session?.Dispose();tray.Dispose();
        };
    }
    protected override async void OnShown(EventArgs e){
        base.OnShown(e);
        var smoke=Environment.GetCommandLineArgs().Contains("--smoke");
        try{
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LensBridge","WebView"),
                new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required --disable-background-timer-throttling --disable-renderer-backgrounding"));
            await web.EnsureCoreWebView2Async(env);
            session=new Session(web.CoreWebView2,x=>state.Text=x,x=>stats.Text=x);
            await session.Ready.WaitAsync(TimeSpan.FromSeconds(12));
            if(smoke){
                var result=await web.ExecuteScriptAsync("typeof RTCPeerConnection + ':' + memory.byteLength");
                if(result!="\"function:33177600\"")throw new Exception(result);
#if INTEGRATION
                await web.ExecuteScriptAsync(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"loopback.js")));
                for(int i=0;i<100;i++){
                    await Task.Delay(200);
                    if(await web.ExecuteScriptAsync("dc?.readyState")=="\"open\"")session.Control("zoom",2);
                    var current=await web.ExecuteScriptAsync("window.testState");
                    if(current=="\"zoom\"" && session.Frames>=45 && session.AudioBlocks>=20)break;
                    if(i==99)throw new Exception($"{current} {session.Frames} frames {session.AudioBlocks} blocks {state.Text} {stats.Text}");
                }
#endif
            }
        }catch(Exception ex){state.Text=ex.Message;Environment.ExitCode=1;
            if(smoke)File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"smoke.log"),ex.ToString());}
        if(smoke)Close();
    }
    [STAThread] static void Main(){ApplicationConfiguration.Initialize();Application.Run(new Dashboard());}
}



