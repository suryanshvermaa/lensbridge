using System.Drawing.Imaging;
using System.Runtime.InteropServices;
namespace LensBridge;
sealed class MonitorWindow:Form{
    [DllImport("user32")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder name,int max);
    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr h,int attribute,ref int value,int size);
    protected override bool ShowWithoutActivation=>true;
    protected override CreateParams CreateParams{
        get{
            var cp=base.CreateParams;
            // TOOLWINDOW and NOACTIVATE exclude the monitor from the switcher
            // and keep focus on the app underneath while dragging.
            cp.ExStyle=(cp.ExStyle & ~0x40000)|0x80|0x08000000;
            return cp;
        }
    }
    bool switching;
    long showAfter;
    readonly System.Text.StringBuilder foregroundClass=new(128);
    static bool Down(int key)=>GetAsyncKeyState(key)<0;
    void CheckSwitcher(){
        long now=Environment.TickCount64;
        bool chord=Down(0x12)||Down(0x5b)||Down(0x5c)||(Down(0x11)&&Down(9));
        var foreground=GetForegroundWindow();
        bool taskView=GetClassName(foreground,foregroundClass,foregroundClass.Capacity)>0 &&
            foregroundClass.ToString() is "MultitaskingViewFrame" or "TaskSwitcherWnd" or "XamlExplorerHostIslandWindow";
        if(chord||taskView){
            showAfter=now+220;
            if(!switching && Visible){switching=true;Hide();}
        }else if(switching && now>=showAfter){
            switching=false;
            Protect();Show();TopMost=true;
        }
    }
    [DllImport("user32")] static extern bool SetWindowDisplayAffinity(IntPtr h,uint mode);
    [DllImport("user32")] static extern bool GetWindowDisplayAffinity(IntPtr h,out uint mode);
    [DllImport("user32")] static extern bool RegisterHotKey(IntPtr h,int id,uint modifiers,uint key);
    [DllImport("user32")] static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32")] static extern bool SetLayeredWindowAttributes(IntPtr h,uint key,byte alpha,uint flags);
    [DllImport("user32",EntryPoint="GetWindowLongW")] static extern int Style(IntPtr h,int index);
    [DllImport("user32",EntryPoint="SetWindowLongW")] static extern int SetStyle(IntPtr h,int index,int value);
    readonly ProgramFeed feed=new();
    readonly System.Windows.Forms.Timer timer=new(){Interval=45};
    readonly NotifyIcon tray=new(){Text="LensBridge Program",ContextMenuStrip=new()};
    readonly Button dismiss=new(){
        Text="×",AccessibleName="Close monitor",TabStop=false,Visible=false,
        FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(21,32,44),ForeColor=Color.White,
        Cursor=Cursors.Hand,TextAlign=ContentAlignment.MiddleCenter,
        FlatAppearance={BorderSize=0,MouseOverBackColor=Color.FromArgb(185,42,59)}
    };
    Bitmap? frame;
    bool locked,protectedWindow,hotkey;
    double aspect=16d/9;
    Point? drag;
    [StructLayout(LayoutKind.Sequential)]struct BoundsRect{public int Left,Top,Right,Bottom;}
    public MonitorWindow(){
        Text="LensBridge Program";
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        TopMost=DoubleBuffered=true;
        FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=false;
        ClientSize=new(400,225);
        StartPosition=FormStartPosition.Manual;
        var screen=Screen.PrimaryScreen!.WorkingArea;
        Location=new(screen.Right-Width-20,screen.Top+20);
        BackColor=Color.FromArgb(12,19,28);
        dismiss.Font=new Font("Segoe UI",15f,FontStyle.Regular);
        dismiss.Click+=(_,_)=>Close();
        Controls.Add(dismiss);
        void PlaceClose(){
            int side=32*DeviceDpi/96,margin=10*DeviceDpi/96;
            dismiss.SetBounds(ClientSize.Width-side-margin,margin,side,side);
        }
        PlaceClose();
        ClientSizeChanged+=(_,_)=>PlaceClose();
        DpiChanged+=(_,_)=>PlaceClose();
        tray.Icon=Icon;
        tray.DoubleClick+=(_,_)=>Unlock();
        tray.ContextMenuStrip!.Items.Add("Unlock and show",null,(_,_)=>Unlock());
        tray.ContextMenuStrip.Items.Add("Toggle click-through",null,(_,_)=>Toggle());
        tray.ContextMenuStrip.Items.Add("Reset size",null,(_,_)=>Fit(400));
        tray.ContextMenuStrip.Items.Add("Close monitor",null,(_,_)=>Close());
        tray.Visible=true;
        timer.Tick+=(_,_)=>{
            CheckSwitcher();
            dismiss.Visible=Visible && !locked && drag==null && ClientRectangle.Contains(PointToClient(Cursor.Position));
            if(WindowState==FormWindowState.Minimized || !protectedWindow)return;
            if(feed.Read()){
                if(frame?.Width!=feed.Width || frame.Height!=feed.Height){
                    frame?.Dispose();frame=new Bitmap(feed.Width,feed.Height,PixelFormat.Format32bppRgb);
                    aspect=(double)feed.Width/feed.Height;
                    Fit(Width);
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
        int enabled=1;
        DwmSetWindowAttribute(Handle,11,ref enabled,4);
        DwmSetWindowAttribute(Handle,12,ref enabled,4);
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
        // The WinForms Opacity setter rebuilds the extended styles and clears
        // WS_EX_TRANSPARENT. Keep both flags and the original picture opacity.
        if(locked && !SetLayeredWindowAttributes(Handle,0,255,2)){
            SetStyle(Handle,-20,style);
            locked=false;
        }
        Protect();
    }
    void Unlock(){if(locked)Toggle();WindowState=FormWindowState.Normal;if(!switching)Show();}
    Size PictureSize(int width){
        var screen=Screen.FromControl(this).WorkingArea;
        int max=Math.Max(1,Math.Min(screen.Width,(int)(screen.Height*aspect)));
        int w=Math.Clamp(width,Math.Min(max,160),max);
        return new Size(w,Math.Max(1,(int)Math.Round(w/aspect)));
    }
    void Fit(int width){
        var screen=Screen.FromControl(this).WorkingArea;
        var size=PictureSize(width);
        Bounds=new Rectangle(Math.Clamp(Left,screen.Left,screen.Right-size.Width),
            Math.Clamp(Top,screen.Top,screen.Bottom-size.Height),size.Width,size.Height);
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x312){Toggle();return;}
        if(m.Msg==0x84 && !locked){ // WM_NCHITTEST
            int packed=unchecked((int)m.LParam);
            var p=PointToClient(new Point((short)packed,(short)(packed>>16)));
            int edge=Math.Max(5,DeviceDpi/16);
            bool left=p.X<edge,right=p.X>=Width-edge;
            int hit=p.Y<edge?(left?13:right?14:12):
                p.Y>=Height-edge?(left?16:right?17:15):left?10:right?11:1;
            m.Result=hit;return;
        }
        if(m.Msg==0x214){ // WM_SIZING
            var box=Marshal.PtrToStructure<BoundsRect>(m.LParam);
            int edge=(int)m.WParam;
            var size=PictureSize(edge is 3 or 6?(int)Math.Round((box.Bottom-box.Top)*aspect):box.Right-box.Left);
            if(edge is 1 or 4 or 7)box.Left=box.Right-size.Width;
            else box.Right=box.Left+size.Width;
            if(edge is 3 or 4 or 5)box.Top=box.Bottom-size.Height;
            else box.Bottom=box.Top+size.Height;
            Marshal.StructureToPtr(box,m.LParam,false);
            m.Result=1;return;
        }
        base.WndProc(ref m);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Button==MouseButtons.Left && !locked){
            if(e.Clicks==2)Fit(Width>450?400:640);
            else drag=e.Location;
        }
        if(e.Button==MouseButtons.Right)tray.ContextMenuStrip!.Show(this,e.Location);
        base.OnMouseDown(e);
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(drag is Point offset && e.Button==MouseButtons.Left && !locked)
            Location=Point.Subtract(Cursor.Position,new Size(offset));
        base.OnMouseMove(e);
    }
    protected override void OnMouseCaptureChanged(EventArgs e){
        drag=null;base.OnMouseCaptureChanged(e);
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        var area=ClientRectangle;
        if(!protectedWindow || frame==null){
            TextRenderer.DrawText(g,protectedWindow?"Waiting for OBS · check LensBridge plugin":"Preview blocked · capture exclusion unavailable",Font,area,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak);
            return;
        }
        g.DrawImage(frame,area);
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
