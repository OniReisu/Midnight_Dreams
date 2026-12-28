using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace Skua.Manager.Avalonia.Services;

internal static class RecoveryFaults
{
    // Query Windows only after a tracked process exits. No timer or generic hang
    // report is sufficient to identify a faulting client.
    internal static async Task<HashSet<ProcessKey>> ReadAsync(string executable,CancellationToken stop)
    {
        var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"wevtutil.exe"))
        {
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,
            StandardOutputEncoding=System.Text.Encoding.Unicode,
            ArgumentList={"qe","Application",
                "/q:*[System[Provider[@Name='Application Error'] and EventID=1000] and EventData[Data[@Name='AppName']='Nachtua.exe']]",
                "/uni:true","/f:xml","/e:Events","/rd:true","/c:64"}
        };
        using var proc=Process.Start(start) ?? throw new IOException("Windows log query unavailable");
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(stop);
        timeout.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
            var output=await proc.StandardOutput.ReadToEndAsync(timeout.Token);
            await proc.WaitForExitAsync(timeout.Token);
            if(proc.ExitCode!=0)throw new IOException("Windows log query failed");
            return Parse(output,executable);
        }
        finally
        {
            if(!proc.HasExited)proc.Kill();
        }
    }

    internal static HashSet<ProcessKey> Parse(string xml,string executable)
    {
        var result=new HashSet<ProcessKey>();
        foreach(var item in XDocument.Parse(xml).Root!.Elements())
        {
            var ns=item.Name.Namespace;
            var system=item.Element(ns+"System");
            if((string?)system?.Element(ns+"Provider")?.Attribute("Name")!="Application Error" ||
                (string?)system?.Element(ns+"EventID")!="1000")continue;
            string? Field(string name)=>item.Element(ns+"EventData")?.Elements(ns+"Data")
                .FirstOrDefault(x=>(string?)x.Attribute("Name")==name)?.Value;
            if(!string.Equals(Field("AppPath"),executable,StringComparison.OrdinalIgnoreCase))continue;
            long Number(string? value)
            {
                if(value==null)return 0;
                bool hex=value.StartsWith("0x",StringComparison.OrdinalIgnoreCase);
                return long.TryParse(hex?value[2..]:value,hex?System.Globalization.NumberStyles.HexNumber:
                    System.Globalization.NumberStyles.Integer,System.Globalization.CultureInfo.InvariantCulture,out long n)?n:0;
            }
            long pid=Number(Field("ProcessId")),birth=Number(Field("ProcessCreationTime"));
            if(pid is >0 and <=int.MaxValue && birth>0)result.Add(new((int)pid,birth));
        }
        return result;
    }
}
