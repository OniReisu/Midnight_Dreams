using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Skua.Manager.Avalonia.Services;

// An exit can precede Event 1000. Retain candidates briefly, only in memory.
internal sealed class RecoveryQueue
{
    private readonly Dictionary<string,(RecoveryTab Tab,ExitEvidence Exit,DateTime Until)> pending =
        new(StringComparer.OrdinalIgnoreCase);
    public bool Any => pending.Count!=0;
    public void Clear()=>pending.Clear();
    public void NoteExit(RecoveryTab tab,ExitEvidence exit,DateTime now)
    {
        if(tab.Eligible(exit.Child,now) && exit.ChildEnd>0)
            pending[tab.Username]=(tab,exit,now.AddMinutes(1));
    }
    public bool TryNext(DateTime now,HashSet<ProcessKey> events,IEnumerable<string> live,
        Func<string,bool> exists,out RecoveryTab? next)
    {
        next=null;
        foreach(var (name,candidate) in pending.ToArray())
        {
            if(now>=candidate.Until || !candidate.Tab.CanLaunch(live,exists))
                pending.Remove(name);
            else if(next==null && candidate.Exit.Matches(events))
            {
                next=candidate.Tab;
                pending.Remove(name);
            }
        }
        return next!=null;
    }
}

internal sealed class RecoveryMonitor(string executable,Func<bool> enabled,Func<RecoveryTab,Task<bool>> launch,
    Action<string> log, string? reportDirectory=null,
    Func<string,CancellationToken,Task<HashSet<ProcessKey>>>? readFaults=null) : IDisposable
{
    private sealed class Session(Process client,Process? host,RecoveryTab tab) : IDisposable
    {
        public readonly Process Client=client;
        public readonly Process? Host=host;
        public RecoveryTab Tab=tab;
        public void Dispose(){Client.Dispose();Host?.Dispose();}
    }
    private readonly Dictionary<int,Session> sessions=new();
    private readonly RecoveryQueue queue=new();
    private readonly RecoveryPolicy limit=new();
    private readonly CancellationTokenSource shutdown=new();
    private readonly string DirectoryPath=reportDirectory ?? Path.Combine(Path.GetTempPath(),"VibeSkuaTabs");
    private static ProcessKey Key(Process process)=>new(process.Id,process.StartTime.ToFileTimeUtc());
    private bool SameImage(Process process) =>
        string.Equals(process.MainModule?.FileName,executable,StringComparison.OrdinalIgnoreCase);

    private RecoveryTab? Report(int pid)
    {
        try
        {
            using var stream=new FileStream(Path.Combine(DirectoryPath,$"{pid}.location.json"),
                FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            return stream.Length<=65536?JsonSerializer.Deserialize<RecoveryTab>(stream):null;
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException){return null;}
    }

    private Process? FindHost(int pid,long childBirth)
    {
        if(pid<=0)return null;
        Process? host=null;
        try
        {
            host=Process.GetProcessById(pid);
            if(SameImage(host) && Key(host).Birth<=childBirth && !host.HasExited)
            {
                _=host.Handle;
                return host;
            }
        }
        catch(Exception e) when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception){}
        host?.Dispose();
        return null;
    }

    private void Clear()
    {
        foreach(var session in sessions.Values)session.Dispose();
        sessions.Clear();
        queue.Clear();
    }

    // The tab host can remove location.json before the next poll. The client
    // independently revokes this run's marker on pause, stop, logout or completion.
    private bool StillArmed(int pid, string? id)
    {
        if (!Guid.TryParseExact(id, "N", out _)) return false;
        try
        {
            using var marker = File.OpenRead(Path.Combine(DirectoryPath, $"{pid}.recovery"));
            using var reader = new StreamReader(marker);
            return marker.Length == 32 && reader.ReadToEnd() == id;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    private void ReadExits(DateTime now)
    {
        foreach(var (pid,session) in sessions.ToArray())
        {
            if(!session.Client.HasExited)continue;
            sessions.Remove(pid);
            using(session)
            {
                var child=Key(session.Client);
                var parent=session.Host;
                var evidence=new ExitEvidence(child,parent==null?null:Key(parent),
                    session.Client.ExitTime.ToFileTimeUtc(),
                    parent?.HasExited==true?parent.ExitTime.ToFileTimeUtc():0);
                // A final paused/stopped report supersedes the previous active sample.
                var latest=Report(pid);
                var last=latest?.ProcessBirth==child.Birth ? latest : session.Tab;
                if (StillArmed(pid, last.RecoveryId))
                    queue.NoteExit(last,evidence,now);
            }
        }
    }

    private HashSet<string> Observe(DateTime now)
    {
        var live=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(executable)))
        {
            bool retained=false;
            try
            {
                int pid=process.Id;
                var tab=Report(pid);
                if(tab==null || string.IsNullOrWhiteSpace(tab.Username))continue;
                var key=Key(process);
                if(tab.ProcessBirth!=key.Birth)continue;
                live.Add(tab.Username);
                if(!tab.Eligible(key,now))
                {
                    if(sessions.Remove(pid,out var gone))gone.Dispose();
                    continue;
                }
                if(sessions.TryGetValue(pid,out var old))
                {
                    if(old.Tab.ProcessBirth==key.Birth)old.Tab=tab;
                    continue;
                }
                if(!SameImage(process) || process.HasExited)continue;
                // Pin the process handle so exit time remains available after tab cleanup.
                _=process.Handle;
                sessions.Add(pid,new Session(process,FindHost(tab.HostPid,key.Birth),tab));
                retained=true;
            }
            catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
            finally{if(!retained)process.Dispose();}
        }
        return live;
    }

    internal async Task PollAsync(CancellationToken token)
    {
        if(!enabled()){Clear();return;}
        var now=DateTime.UtcNow;
        ReadExits(now);
        var live=Observe(now);
        if(!queue.Any)return;
        // Expire unknown exits even when Windows event reading is unavailable.
        queue.TryNext(now,new(),live,File.Exists,out _);
        if(!queue.Any)return;
        var events=await (readFaults ?? RecoveryFaults.ReadAsync)(executable,token);
        token.ThrowIfCancellationRequested();
        if(!enabled()){Clear();return;}
        now=DateTime.UtcNow;
        if(!queue.TryNext(now,events,Observe(now),File.Exists,out var tab) || tab==null)return;
        if(!limit.TryReserve(tab.Username,now))
        {
            log($"Rate limit for {tab.Username}");
            return;
        }
        bool sent=await launch(tab);
        log($"Confirmed crash for {tab.Username}, {Path.GetFileName(tab.RunningPath)}, launch requested={sent}");
    }

    public void Start()=>_ = Task.Run(async ()=>
    {
        var token=shutdown.Token;
        log($"Native crash monitoring started. Enabled={enabled()}. No saved sessions loaded.");
        try
        {
            while(!token.IsCancellationRequested)
            {
                try{await PollAsync(token);}
                catch(Exception e) when(!token.IsCancellationRequested){log($"Skipped recovery check ({e.GetType().Name})");}
                await Task.Delay(2000,token);
            }
        }
        catch(OperationCanceledException) when(token.IsCancellationRequested){}
        finally{Clear();}
    });
    public void Dispose()=>shutdown.Cancel();
}
