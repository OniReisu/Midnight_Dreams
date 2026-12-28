using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using Skua.Manager.Avalonia.Services;

if(args.Contains("--sample-tab"))
{
    Console.ReadLine();
    return;
}
int count=0;
void Check(bool ok,string label)
{
    if(!ok)throw new Exception(label);
    count++;
}
Check(Skua.App.Avalonia.Services.RecoveryServer.Name("\"Gravelyn\"","Twilly")=="Gravelyn","live server overrides cached or shared socket");
Check(Skua.App.Avalonia.Services.RecoveryServer.Name("null","Gravelyn")=="Gravelyn","last successful server");
Check(Skua.App.Avalonia.Services.RecoveryServer.Name("undefined",null)=="","no guessed world");
var now=DateTime.UtcNow;
var child=new ProcessKey(100,1234);
var host=new ProcessKey(99,200);
var script=Path.GetFullPath("Example Folder/Quest.cs");
var tab=new RecoveryTab("Example", "Gravelyn", script, "ExampleProfile", true,false,true,now,1234,99,"group1"){LoggedIn=true};
Check(tab.Eligible(child,now),"active ordinary script");
Check(!tab.Eligible(child with {Birth=777},now),"reused PID");
Check(!tab.Eligible(child,now.AddMinutes(1)),"stale report");
Check(!(tab with {ScriptPaused=true}).Eligible(child,now),"paused");
Check(!(tab with {ScriptRunning=false}).Eligible(child,now),"manual stop");
Check(!(tab with {LoggedIn=false}).Eligible(child,now),"logged out");
Check((tab with {LoggedIn=true,Playing=false}).Eligible(child,now),"dead character remains logged in");
Check(!(tab with {Server=""}).Eligible(child,now),"unknown server");
Check(!(tab with {RunningPath="Quest.cs"}).Eligible(child,now),"ambiguous filename");
Check(!(tab with {Storage="../wrong"}).Eligible(child,now),"bad options key");
var other=tab with {RunningPath=Path.GetFullPath("other/Quest.cs")};
Check(!tab.CanLaunch(new[]{"EXAMPLE"},_=>true),"duplicate blocked");
Check(!tab.CanLaunch(Array.Empty<string>(),_=>false),"missing file blocked");
Check(tab.CanLaunch(Array.Empty<string>(),p=>p==script),"saved file");
var argsList=new ProcessStartInfo();
other.AddScriptArguments(argsList);
Check(argsList.ArgumentList.Contains(other.RunningPath) && !argsList.ArgumentList.Contains(script)
    && argsList.ArgumentList.Contains("ExampleProfile"),"exact path and profile");
var closed=new ExitEvidence(child,host,3000,2900);
Check(!closed.Matches(new()),"normal close");
Check(!closed.Matches(new(){new ProcessKey(100,1233)}),"old fault");
Check(closed.Matches(new(){child}),"client fault");
Check(closed.Matches(new(){host}),"host cascade");
Check(!(closed with {ChildEnd=2800}).Matches(new(){host}),"closed earlier");
Check(!(closed with {ChildEnd=0}).Matches(new(){child}),"still alive");
Check(!(closed with {ChildEnd=60003000}).Matches(new(){host}),"late child exit");
var limiter=new RecoveryPolicy();
Check(limiter.TryReserve("Example",now),"first launch");
Check(!limiter.TryReserve("example",now.AddSeconds(179)),"cooldown");
Check(limiter.TryReserve("Example",now.AddMinutes(3)) && limiter.TryReserve("Example",now.AddMinutes(6)),"three launches");
Check(!limiter.TryReserve("Example",now.AddMinutes(9)),"hourly cap");
Check(limiter.TryReserve("Example",now.AddHours(1)),"expiry");
string exe=Path.GetFullPath("Nachtua.exe");
string xml=$"<Events><Event><System><Provider Name='Application Error'/><EventID>1000</EventID></System><EventData><Data Name='ProcessId'>0x64</Data><Data Name='ProcessCreationTime'>0x4d2</Data><Data Name='AppPath'>{System.Security.SecurityElement.Escape(exe)}</Data></EventData></Event></Events>";
Check(RecoveryFaults.Parse(xml,exe).SetEquals(new[]{child}),"event match");
Check(RecoveryFaults.Parse(xml.Replace("1000","1002"),exe).Count==0,"hang excluded");
Check(RecoveryFaults.Parse(xml,exe+"2").Count==0,"other executable");
var faults=await RecoveryFaults.ReadAsync(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VibeSkua","current","Nachtua.exe"),default);
Console.WriteLine("Matching historical Windows crash records read: "+faults.Count);
var pending=new RecoveryQueue();
Check(!pending.TryNext(now,new(){child},Array.Empty<string>(),_=>true,out _),"empty startup");
pending.NoteExit(tab,closed,now);
Check(!pending.TryNext(now,new(),Array.Empty<string>(),_=>true,out _),"exit alone insufficient");
Check(pending.TryNext(now.AddSeconds(3),new(){host},Array.Empty<string>(),_=>true,out var restore)
    && restore==tab,"delayed shared host fault restores correct script");
Check(!pending.TryNext(now.AddSeconds(4),new(){host},Array.Empty<string>(),_=>true,out _),"one shot");
pending.NoteExit(tab,closed,now);
Check(!pending.TryNext(now,new(){child},new[]{"example"},_=>true,out _),"manual launch cancels pending");
Check(!pending.TryNext(now.AddSeconds(1),new(){child},Array.Empty<string>(),_=>true,out _),"remains cancelled");
pending.NoteExit(tab,closed,now);
Check(!pending.TryNext(now.AddSeconds(61),new(){child},Array.Empty<string>(),_=>true,out _),"late crash record");
pending.NoteExit(tab with {ScriptPaused=true},closed,now);
Check(!pending.TryNext(now,new(){child},Array.Empty<string>(),_=>true,out _),"paused exit");
var state=System.Text.Json.JsonSerializer.Serialize(tab);
Check(System.Text.Json.JsonSerializer.Deserialize<RecoveryTab>(state)==tab,"status roundtrip");
int launched=0;
using(var monitor=new RecoveryMonitor(exe,()=>true,_=>{launched++;return System.Threading.Tasks.Task.FromResult(true);},_=>{}))
{
    await monitor.PollAsync(default);
    Check(launched==0,"native monitor never launches on cold start");
}
// Exercise real process birth/exit timestamps with a disposable console child.
// Only the Windows fault set and launch destination are substituted.
var fixture=Directory.CreateTempSubdirectory("Manager-recovery-");
try
{
    var sample=Path.Combine(AppContext.BaseDirectory,"ManagerRecoveryTests.exe");
    string path=Path.Combine(fixture.FullName,"Any script.cs");
    File.WriteAllText(path,"// inert");
    foreach(string scenario in new[]{"manual","verified","pause","pauseCleanup","stopped","nextScript","disabled","stale"})
    {
        int sends=0;
        bool enabled=true;
        var evidence=new HashSet<ProcessKey>();
        using var monitor=new RecoveryMonitor(sample,()=>enabled,job=>
        {
            Check(job.RunningPath==path && job.Username=="Example" && job.Server=="Gravelyn" && job.Storage=="ExampleProfile","session roundtrip");
            sends++;
            return System.Threading.Tasks.Task.FromResult(true);
        },_=>{},fixture.FullName,(_,_)=>System.Threading.Tasks.Task.FromResult(evidence));
        using var proc=Process.Start(new ProcessStartInfo(sample,"--sample-tab"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true})!;
        var birth=proc.StartTime.ToFileTimeUtc();
        var record=tab with {RunningPath=path,RecoveryId=Guid.NewGuid().ToString("N"),ProcessBirth=birth,HostPid=0,UpdatedUtc=DateTime.UtcNow};
        string report=Path.Combine(fixture.FullName,proc.Id+".location.json");
        string marker=Path.Combine(fixture.FullName,proc.Id+".recovery");
        File.WriteAllText(marker,record.RecoveryId);
        File.WriteAllText(report,System.Text.Json.JsonSerializer.Serialize(record));
        await monitor.PollAsync(default);
        Check(sends==0,"never launch while active");
        if(scenario=="disabled")enabled=false;
        if(scenario=="pause")File.WriteAllText(report,System.Text.Json.JsonSerializer.Serialize(record with {ScriptPaused=true}));
        if(scenario is "verified" or "pauseCleanup" or "stopped")File.Delete(report);
        if(scenario is "pauseCleanup" or "stopped")File.Delete(marker);
        if(scenario=="nextScript")File.WriteAllText(marker,Guid.NewGuid().ToString("N"));
        proc.StandardInput.Close();
        Check(proc.WaitForExit(5000),"child shutdown");
        if(scenario!="manual")evidence.Add(new(proc.Id,scenario=="stale"?birth-1:birth));
        await monitor.PollAsync(default);
        await monitor.PollAsync(default);
        Check(sends==(scenario=="verified"?1:0),"native process "+scenario);
    }
}
finally{fixture.Delete(true);}
Console.WriteLine($"Passed {count} recovery checks.");

