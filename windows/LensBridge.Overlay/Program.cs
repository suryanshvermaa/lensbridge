using System.Drawing.Imaging;
using System.Runtime.InteropServices;
namespace LensBridge;
sealed class MonitorWindow:Form{
    [DllImport("user32")] static extern bool SetWindowDisplayAffinity(IntPtr h,uint mode);
    [DllImport("user32")] static extern bool GetWindowDisplayAffinity(IntPtr h,out uint mode);
    [DllImport("user32")] static extern bool RegisterHotKey(IntPtr h,int id,uint modifiers,uint key);
    [DllImport("user32")] static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32",EntryPoint="GetWindowLongW")] static extern int Style(IntPtr h,int index);
    [DllImport("user32",EntryPoint="SetWindowLongW")] static extern int SetStyle(IntPtr h,int index,int value);
    readonly ProgramFeed feed=new();
    readonly System.Windows.Forms.Timer timer=new(){Interval=45};
    readonly NotifyIcon tray=new(){Text="LensBridge Program",ContextMenuStrip=new()};
    Bitmap? frame;
    bool locked,protectedWindow,hotkey;
    const int bar=34;
    public MonitorWindow(){
        Text="LensBridge Program";
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        TopMost=DoubleBuffered=true;
        FormBorderStyle=FormBorderStyle.SizableToolWindow;
        ClientSize=new(400,225+bar);
        MinimumSize=new(260,180);
        StartPosition=FormStartPosition.Manual;
        var screen=Screen.PrimaryScreen!.WorkingArea;
        Location=new(screen.Right-Width-20,screen.Top+20);
        BackColor=Color.FromArgb(12,19,28);
        tray.Icon=Icon;
        tray.DoubleClick+=(_,_)=>Unlock();
        tray.ContextMenuStrip!.Items.Add("Unlock and show",null,(_,_)=>Unlock());
        tray.ContextMenuStrip.Items.Add("Close monitor",null,(_,_)=>Close());
        tray.Visible=true;
        timer.Tick+=(_,_)=>{
            if(WindowState==FormWindowState.Minimized || !protectedWindow)return;
            if(feed.Read()){
                if(frame?.Width!=feed.Width || frame.Height!=feed.Height){
                    frame?.Dispose();frame=new Bitmap(feed.Width,feed.Height,PixelFormat.Format32bppRgb);
                }
                var bits=frame.LockBits(new Rectangle(Point.Empty,frame.Size),ImageLockMode.WriteOnly,frame.PixelFormat);
                try{Marshal.Copy(feed.Pixels,0,bits.Scan0,feed.Width*feed.Height*4);}finally{frame.UnlockBits(bits);}
                Invalidate();
            }else if(!feed.Fresh && frame!=null){frame.Dispose();frame=null;Invalidate();}
        };
    }
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);
        hotkey=RegisterHotKey(Handle,1,0x4003,(uint)Keys.L);
        Protect();
    }
    void Protect(){
        protectedWindow=SetWindowDisplayAffinity(Handle,0x11) && GetWindowDisplayAffinity(Handle,out uint mode) && mode==0x11;
        Invalidate();
    }
    protected override void OnShown(EventArgs e){
        base.OnShown(e);Protect();
        if(Environment.GetCommandLineArgs().Contains("--smoke")){
            Environment.ExitCode=protectedWindow?0:2;
            BeginInvoke(Close);
        }else timer.Start();
    }
    void Toggle(){
        locked=!locked;
        var style=Style(Handle,-20);
        SetStyle(Handle,-20,locked?style|0x80020:style&~0x80020);
        if(locked)Opacity=.98;else Opacity=1;
        Protect();
    }
    void Unlock(){if(locked)Toggle();WindowState=FormWindowState.Normal;Show();Activate();}
    protected override void WndProc(ref Message m){
        if(m.Msg==0x312){Toggle();return;}
        base.WndProc(ref m);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Y<bar)Toggle();
        else if(e.Clicks==2)ClientSize=ClientSize.Width>450?new(400,259):new(640,394);
        base.OnMouseDown(e);
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        var area=new Rectangle(0,bar,ClientSize.Width,ClientSize.Height-bar);
        string caption=locked?"Locked · double-click tray to unlock":"Click for pass-through"+(hotkey?"    Ctrl+Alt+L":"");
        TextRenderer.DrawText(g,caption,Font,new Rectangle(8,0,area.Width-10,bar),Color.Turquoise,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);
        if(!protectedWindow || frame==null){
            TextRenderer.DrawText(g,protectedWindow?"Waiting for OBS · check LensBridge plugin":"Preview blocked · capture exclusion unavailable",Font,area,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak);
            return;
        }
        float s=Math.Min((float)area.Width/frame.Width,(float)area.Height/frame.Height);
        float w=frame.Width*s,h=frame.Height*s;
        g.DrawImage(frame,(area.Width-w)/2,bar+(area.Height-h)/2,w,h);
        g.FillRectangle(Brushes.Turquoise,0,ClientSize.Height-5,area.Width*Math.Clamp(feed.Left,0,1),2);
        g.FillRectangle(Brushes.LimeGreen,0,ClientSize.Height-2,area.Width*Math.Clamp(feed.Right,0,1),2);
    }
    protected override void OnFormClosed(FormClosedEventArgs e){
        if(hotkey)UnregisterHotKey(Handle,1);
        timer.Dispose();feed.Dispose();frame?.Dispose();tray.Dispose();base.OnFormClosed(e);
    }
    [STAThread]static void Main(){
        ApplicationConfiguration.Initialize();
        Application.Run(new MonitorWindow());
    }
}
