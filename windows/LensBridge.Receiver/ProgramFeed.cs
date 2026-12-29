using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
namespace LensBridge;

sealed class ProgramFeed:IDisposable {
    const string Name=@"Local\LensBridge.Program.v1";
    [DllImport("kernel32")] static extern long GetTickCount64();
    MemoryMappedViewAccessor? view;
    Mutex? guard;
    long last,attempt;
    public int Width,Height;
    public float Left,Right;
    public readonly byte[] Pixels=new byte[640*640*4];
    public bool Fresh=>last!=0 && GetTickCount64()-last is >=0 and <1000;
    public bool Read(){
        long now=GetTickCount64();
        if(view==null){
            if(now-attempt<1000)return false;
            attempt=now;
            try{
                using var file=MemoryMappedFile.OpenExisting(Name);
                guard=Mutex.OpenExisting(@"Local\LensBridge.Program.Lock.v1");
                view=file.CreateViewAccessor(0,32+Pixels.Length);
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException or WaitHandleCannotBeOpenedException or ArgumentException){
                Dispose();return false;
            }
        }
        view.Write(0,now);
        try{if(!guard!.WaitOne(0))return false;}catch(AbandonedMutexException){}
        try{
            long stamp=view.ReadInt64(8);
            if(stamp==last || now-stamp is <0 or >1000)return false;
            int w=view.ReadInt32(24),h=view.ReadInt32(28);
            if(w is <2 or >640 || h is <2 or >640)return false;
            view.ReadArray(32,Pixels,0,w*h*4);
            Left=view.ReadSingle(16);Right=view.ReadSingle(20);
            Width=w;Height=h;last=stamp;
            return true;
        }finally{guard!.ReleaseMutex();}
    }
    public void Dispose(){view?.Dispose();guard?.Dispose();view=null;guard=null;last=0;}
}
