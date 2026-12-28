# Exercise the host's actual interop wrapper against a window whose thread isn't pumping.
$ErrorActionPreference="Stop"
$src=Get-Content "$PSScriptRoot/../../Skua.App.Avalonia/Views/TabbedHostWindow.axaml.cs" -Raw
$start=$src.LastIndexOf('[DllImport', $src.IndexOf('public static extern IntPtr SendMessage'))
$end=$src.IndexOf('[DllImport',$src.IndexOf('public static extern IntPtr SendMessage')+1)
$wrapper=$src.Substring($start,$end-$start)
Add-Type -TypeDefinition @"
using System;
using System.Threading;
using System.Runtime.InteropServices;
public static class HostWaitTest {
 $wrapper
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]
 static extern IntPtr CreateWindowEx(int a,string cls,string title,int style,int x,int y,int w,int h,IntPtr parent,IntPtr menu,IntPtr inst,IntPtr data);
 public static long Run(){
    IntPtr hwnd=IntPtr.Zero;
    var created=new ManualResetEventSlim();
    var stalled=new Thread(()=>{
      hwnd=CreateWindowEx(0,"STATIC","",0,0,0,0,0,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
      created.Set();
      Thread.Sleep(1800);
    });
    stalled.Start();
    created.Wait();
    if(hwnd==IntPtr.Zero)throw new Exception("Window creation failed");
    var sw=System.Diagnostics.Stopwatch.StartNew();
    SendMessage(hwnd,1480,IntPtr.Zero,IntPtr.Zero);
    sw.Stop(); stalled.Join();
    return sw.ElapsedMilliseconds;
 }
}
"@
$ms=[HostWaitTest]::Run()
if($ms -gt 900){throw "Host blocked for $ms ms waiting on stalled child"}
"Stalled child returned in $ms ms"
