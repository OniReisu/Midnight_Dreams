using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace Skua.Manager.Avalonia.Services;

internal readonly record struct ProcessKey(int Pid, long Birth);

internal record RecoveryTab(string Username, string Server, string RunningPath, string? Storage,
    bool ScriptRunning, bool ScriptPaused, bool Playing, DateTime UpdatedUtc, long ProcessBirth,
    int HostPid, string? HostInstanceId)
{
    public string? RecoveryId { get; init; }
    public bool LoggedIn { get; init; }
    public bool Eligible(ProcessKey key, DateTime now) =>
        ScriptRunning && !ScriptPaused && LoggedIn && key.Birth == ProcessBirth && ProcessBirth > 0 &&
        UpdatedUtc <= now.AddSeconds(2) && UpdatedUtc >= now.AddSeconds(-15) &&
        !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrWhiteSpace(Server) &&
        !string.IsNullOrWhiteSpace(RunningPath) && Path.IsPathFullyQualified(RunningPath) &&
        Path.GetExtension(RunningPath).Equals(".cs",StringComparison.OrdinalIgnoreCase) &&
        (string.IsNullOrEmpty(Storage) || (Storage.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && Storage is not "." and not "..")) &&
        (string.IsNullOrEmpty(HostInstanceId) || HostInstanceId.All(char.IsLetterOrDigit));

    public bool CanLaunch(IEnumerable<string> live, Func<string,bool> exists) =>
        !live.Contains(Username,StringComparer.OrdinalIgnoreCase) && exists(RunningPath);

    public void AddScriptArguments(ProcessStartInfo start)
    {
        start.ArgumentList.Add("--recover-script");
        start.ArgumentList.Add("--run-script");
        start.ArgumentList.Add(RunningPath);
        if(!string.IsNullOrWhiteSpace(Storage))
        {
            start.ArgumentList.Add("--script-options-storage");
            start.ArgumentList.Add(Storage);
        }
    }
}

internal readonly record struct ExitEvidence(ProcessKey Child,ProcessKey? Host,long ChildEnd,long HostEnd)
{
    public bool Matches(HashSet<ProcessKey> faults) =>
        ChildEnd>0 && (faults.Contains(Child) ||
        Host is { } parent && faults.Contains(parent) && HostEnd>0 &&
        ChildEnd>=HostEnd && ChildEnd-HostEnd<=TimeSpan.FromSeconds(5).Ticks);
}

internal sealed class RecoveryPolicy
{
    private readonly Dictionary<string,Queue<DateTime>> attempts = new(StringComparer.OrdinalIgnoreCase);
    public bool TryReserve(string account,DateTime now)
    {
        if(!attempts.TryGetValue(account,out var history))attempts[account]=history=new();
        while(history.Count>0 && now-history.Peek()>=TimeSpan.FromHours(1))history.Dequeue();
        if(history.Count>=3 || history.Count>0 && now-history.Last()<TimeSpan.FromMinutes(3))return false;
        history.Enqueue(now);
        return true;
    }
}
