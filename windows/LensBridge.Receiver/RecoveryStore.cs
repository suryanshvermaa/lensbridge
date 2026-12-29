using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace LensBridge;

sealed class RecoveryStore(string root):IDisposable {
    FileStream? output;
    string? active,digest;
    long size;
    static string Take(string id){
        if(!Guid.TryParseExact(id,"D",out var guid))throw new InvalidDataException();
        return guid.ToString("D");
    }
    public void Log(JsonElement data){
        var id=Take(data.GetProperty("id").GetString()!);
        var line=data.GetRawText();
        if(line.Length>4096)throw new InvalidDataException();
        Directory.CreateDirectory(root);
        File.AppendAllText(Path.Combine(root,id+".jsonl"),line+"\n");
    }
    static async Task<bool> Verify(string path,string expected){
        await using var input=File.OpenRead(path);
        return Convert.ToHexString(await SHA256.HashDataAsync(input)).Equals(expected,StringComparison.OrdinalIgnoreCase);
    }
    public async Task<long?> Receive(JsonElement msg){
        var name=msg.GetProperty("name").GetString()!;
        if(!Regex.IsMatch(name,@"\A[a-f0-9-]{36}\.(mp4|pcm)\z"))throw new InvalidDataException();
        Take(name[..36]);
        var path=Path.Combine(root,name);
        if(msg.TryGetProperty("size",out var total)){
            Dispose();
            size=total.GetInt64();
            digest=msg.GetProperty("hash").GetString()!;
            if(size is <=0 or >68719476736 || !Regex.IsMatch(digest,@"\A[a-f0-9]{64}\z"))throw new InvalidDataException();
            Directory.CreateDirectory(root);
            if(File.Exists(path)){
                if(await Verify(path,digest))return size;
                throw new IOException("Conflicting take");
            }
            active=path+"."+digest+".part";
            output=new FileStream(active,FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
            if(output.Length>size)throw new InvalidDataException();
            output.Position=output.Length;
            if(new DriveInfo(Path.GetPathRoot(Path.GetFullPath(path))!).AvailableFreeSpace<size-output.Length+200_000_000)
                throw new IOException("Insufficient space");
            if(output.Position<size)return output.Position;
        }else{
            if(output==null||active!=path+"."+digest+".part"||msg.GetProperty("at").GetInt64()!=output.Position)
                throw new InvalidDataException();
            byte[] bytes=msg.GetProperty("data").GetBytesFromBase64();
            if(bytes.Length is <=0 or >32768 || bytes.Length>size-output.Position)throw new InvalidDataException();
            output.Write(bytes);
            if(output.Position<size){
                if(!msg.GetProperty("ack").GetBoolean())return null;
                output.Flush();
                return output.Position;
            }
        }
        var part=active!;
        var hash=digest!;
        var length=size;
        Dispose();
        if(!await Verify(part,hash)){
            File.Move(part,part+"."+Guid.NewGuid()+".invalid");
            throw new InvalidDataException();
        }
        File.Move(part,path);
        return length;
    }
    public void Dispose(){output?.Dispose();output=null;active=null;}
}
