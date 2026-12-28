using System.Net;

namespace LensBridge;
internal static class LocalOffer
{
    // Some phones cannot resolve WebView2's randomized mDNS ICE names.
    // Add a numeric alternative only for the already selected private adapter.
    public static string WithAdapter(string sdp,IPAddress adapter,bool fromPhone=false)
    {
        if(!Pairing.Local(adapter)||IPAddress.IsLoopback(adapter))return sdp;
        var lines=sdp.Split("\r\n");
        var output=new List<string>();
        var seen=new HashSet<string>();
        foreach(var line in lines){
            output.Add(line);
            if(line.StartsWith("m=",StringComparison.Ordinal))seen.Clear();
            if(!line.StartsWith("a=candidate:",StringComparison.Ordinal))continue;
            var fields=line.Split(' ');
            if(fields.Length<8 || fields[6]!="typ" || fields[7]!="host" ||
               !fields[2].Equals("udp",StringComparison.OrdinalIgnoreCase) ||
               !(fields[4].EndsWith(".local",StringComparison.OrdinalIgnoreCase) ||
                 (fromPhone && IPAddress.TryParse(fields[4],out var ip) &&
                  ip.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork && !ip.Equals(adapter))) ||
               !ushort.TryParse(fields[5],out var port) || port==0 ||
               !seen.Add(fields[1]+" "+fields[5]))continue;
            fields[4]=adapter.ToString();
            fields[0]="a=candidate:LB"+seen.Count;
            output.Add(string.Join(" ",fields));
        }
        return string.Join("\r\n",output);
    }
}
