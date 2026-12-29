using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Globalization;
namespace LensBridge;
sealed class Timeline {
    public record Gap(long Start,long End);
    public List<Gap> Gaps {get;}=[];
    public long? Offset;
    public int Drops,Freezes;
    public bool Paused,SceneChange;
    public int[]? Region;
    public bool LayoutChanged;
    public static Timeline Read(string video){
        var log=Path.ChangeExtension(video,".jsonl");
        var plan=new Timeline();
        if(!File.Exists(log))return plan;
        long? gap=null;
        string? scene=null;
        var offsets=new List<long>();
        foreach(var line in File.ReadLines(log)){
            using var doc=JsonDocument.Parse(line);
            var row=doc.RootElement;
            long ms=row.GetProperty("ms").GetInt64();
            if(ms<0||ms>604800000)continue;
            var kind=row.GetProperty("event").GetString();
            if(kind=="layout" && row.TryGetProperty("rect",out var box)){
                var values=box.Deserialize<int[]>();
                if(values is not [>=0,>=0,>1,>1] || (plan.Region!=null && !plan.Region.SequenceEqual(values)))
                    plan.LayoutChanged=true;
                else plan.Region=values;
            }
            if(kind=="gap" || kind=="disconnect")gap??=ms;
            if(kind is "resume" or "end" && gap is long start && ms>start){
                plan.Gaps.Add(new(start,ms));gap=null;
            }
            if(row.TryGetProperty("drops",out var d))plan.Drops=Math.Max(plan.Drops,d.GetInt32());
            if(row.TryGetProperty("freezes",out var f))plan.Freezes=Math.Max(plan.Freezes,f.GetInt32());
            if(row.TryGetProperty("recording",out var rec)&&rec.ValueKind==JsonValueKind.True){
                if(row.TryGetProperty("paused",out var paused)&&paused.ValueKind==JsonValueKind.True)plan.Paused=true;
                if(row.TryGetProperty("elapsed",out var elapsed)&&elapsed.ValueKind==JsonValueKind.Number&&elapsed.TryGetInt64(out long duration))
                    offsets.Add(duration-ms);
                if(row.TryGetProperty("scene",out var s)){
                    scene??=s.GetString();plan.SceneChange|=scene!=s.GetString();
                }
            }
        }
        if(gap.HasValue)plan.Gaps.Add(new(gap.Value,604800000));
        if(offsets.Count>0){offsets.Sort();plan.Offset=offsets[offsets.Count/2];}
        return plan;
    }
    static string Seconds(long ms)=>(ms/1000d).ToString("0.###",CultureInfo.InvariantCulture);
    public async Task<string> Export(string video,string? program,long offset,int[]? rect,bool preview,bool phoneSound){
        var output=Path.Combine(Path.GetDirectoryName(video)!,Path.GetFileNameWithoutExtension(video)+
            (preview?"-preview-":"-recovered-")+Guid.NewGuid().ToString("N")[..8]+".mp4");
        var start=new ProcessStartInfo("ffmpeg.exe"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true};
        void Add(params string[] args){foreach(var arg in args)start.ArgumentList.Add(arg);}
        Add("-nostdin","-hide_banner","-v","error","-n","-threads","2");
        if(program!=null)Add("-i",program);
        Add("-i",video);
        string sound=Path.ChangeExtension(video,".pcm");
        bool pcm=File.Exists(sound)&&(program==null||phoneSound);
        if(pcm)Add("-f","s16le","-ar","48000","-ac","1","-i",sound);
        if(program!=null){
            if(Gaps.Count==0)throw new InvalidDataException("No missing ranges detected. Export the master instead.");
            if(Gaps.Count>250)throw new InvalidDataException("Too many gaps for a single pass. Export the master.");
            if(Paused||SceneChange)throw new InvalidDataException("Multiple scenes or pauses detected. Export the master for manual editing.");
            string enabled=string.Join("+",Gaps.Select(g=>$"between(t,{Seconds(g.Start+offset)},{Seconds(g.End+offset)})"));
            string scale=rect is [_,_,var w,var h]?$"scale={w}:{h}":"scale=rw:rh";
            var src=rect==null?"[1:v][base]":"[1:v]";
            string pre=rect==null?"[0:v]split[main][base];":"";
            string main=rect==null?"[main]":"[0:v]";
            int x=rect?[0]??0,y=rect?[1]??0;
            Add("-filter_complex_threads","2","-filter_complex",
                $"{pre}{src}{scale},setsar=1,setpts=PTS-STARTPTS+({Seconds(offset)})/TB[phone];{main}[phone]overlay={x}:{y}:eof_action=pass:repeatlast=0:enable='{enabled}'[v]",
                "-map","[v]");
            if(!pcm)Add("-map","0:a?");
        }else Add("-map","0:v:0");
        if(pcm){
            Add("-map",program==null?"1:a":"2:a","-af",offset>=0?$"adelay={offset}:all=1,apad":$"atrim=start={Seconds(-offset)},asetpts=PTS-STARTPTS,apad","-shortest");
        }
        if(preview){
            if(program!=null)Add("-ss",Seconds(Math.Max(0,Gaps[0].Start+offset-1500)));
            Add("-t","8");
        }
        if(program==null)Add("-c:v","copy");
        else Add("-c:v","libx264","-threads","2","-preset","veryfast","-crf",preview?"25":"17");
        Add("-c:a","aac","-movflags","+faststart",output);
        using var process=Process.Start(start)!;
        var error=await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        if(process.ExitCode!=0)throw new IOException(error.Length>450?error[..450]:error);
        return output;
    }
}
