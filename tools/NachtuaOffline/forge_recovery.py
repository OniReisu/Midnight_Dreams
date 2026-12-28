"""Retired Forge recovery implementation retained for offline regression tests.
Nachtua Manager owns crash recovery.
"""
import json, os, re, time, argparse, threading, collections
from pathlib import Path
from datetime import datetime
from forge_crashes import CLIENT, Process, crash_key, crash_events, crash_reason, parents
from urllib.request import Request,build_opener,ProxyHandler

ROOT=Path(os.environ["APPDATA"])/"VibeSkua/options/Army/ForgeArmy/E882EFEEB03C/8008"
STOP=ROOT/"STOP-Recovery.txt"
ROSTER=("Example07","Example13","Example15","Example16","Example14","Example10","Example09","Example01",
        "Example02","Example03","Example04","Example05","Example06","Example12","Example11","Example08")
SCRIPT="ForgeArmyNacht.cs"
LOCK=threading.Lock()

def api(path,body=None):
    request=Request("http://127.0.0.1:8088/api/"+path,
        None if body is None else json.dumps(body).encode(),{"Content-Type":"application/json"})
    with build_opener(ProxyHandler({})).open(request,timeout=35 if body else 5) as response:
        return json.load(response)

def emit(name,event):
    with LOCK,(ROOT/"Recovery.jsonl").open("a",encoding="utf8") as out:
        out.write(json.dumps(dict(time=datetime.now().isoformat(timespec="seconds"),account=name,event=event))+"\n")

def permitted(history,now):
    return (not history or now-history[-1]>=180) and sum(now-v<3600 for v in history)<3

def can_launch(name,tabs):
    return all(t.get("username") and not t["username"].lower().startswith(("skua ","tab ")) and
               t["username"].lower()!=name for t in tabs)

def decide(s,logs,name,finished):
    if finished:return "done"
    if s.get("username","").casefold()!=name or s.get("script_paused"):return "hold"
    loaded=s.get("loaded_script","")
    if loaded and loaded!=SCRIPT:return "hold"
    if s.get("script_running"):return "running" if loaded==SCRIPT else "hold"
    server=s.get("server","").lower()
    if not server:
        for line in reversed(logs):
            m=re.search(r"(?:Connected successfully to|Relogin successful on) ([^.]+)\.",line,re.I)
            if m:
                server=m[1].lower()
                break
    if not s.get("playing") or server!="gravelyn":return "relogin"
    return "start"

def observe(status,name,replacement):
    """Ordinary tabs are read-only. Only a newly crash-launched tab can be started."""
    if status.get("username","").casefold()!=name or status.get("script_paused"):return "hold"
    if status.get("script_running"):
        return "watch" if status.get("playing") and status.get("loaded_script")==SCRIPT else "hold"
    if replacement and not status.get("loaded_script"):return "restore"
    return "hold"

class Tracking:
    def __init__(self,pid,parent,now):
        self.child=Process(pid)
        self.host=None
        self.last=now
        self.gone=None
        if parent:
            try:self.host=Process(parent)
            except (OSError,ValueError):pass
    def close(self):
        self.child.close()
        if self.host:self.host.close()
    def cause(self,events):
        child=self.child.key
        exits={child:self.child.times()[1]}
        parent=None
        if self.host:
            parent=self.host.key
            exits[parent]=self.host.times()[1]
        return crash_reason(child,parent,exits,events)

class Supervisor:
    def __init__(self,stopped):
        self.stopped=stopped
        self.tracked={}
        self.pending={}
        self.history=collections.defaultdict(list)
        self.previous={}

    def state(self,n,v):
        if self.previous.get(n)!=v:
            emit(n,v)
            self.previous[n]=v

    def forget(self,n):
        old=self.tracked.pop(n,None)
        if old:old.close()
        self.pending.pop(n,None)

    def launch(self,n,reason,now):
        # Consume each fault once, including a declined or timed-out launch.
        self.forget(n)
        if not permitted(self.history[n],now):
            self.state(n,"crash held by rate limit")
            return
        saved={a["username"].casefold():a["username"] for a in api("accounts/saved")["accounts"]}
        if n not in saved or not can_launch(n,api("fleet/status")["tabs"]) or self.stopped():return
        self.history[n].append(now)
        self.state(n,"confirmed "+reason+" crash, requesting launch")
        requested=time.time_ns()//100+116444736000000000
        if api("accounts/launch",{"username":saved[n],"server":"Gravelyn"}).get("success"):
            self.pending[n]=dict(deadline=now+120,requested=requested,pid=None,relog=False)
            self.state(n,"crash launch accepted")

    def restore(self,n,pid,suffix,s,now):
        p=self.pending[n]
        if p["pid"] is None:
            proc=Process(pid)
            try:
                if proc.key[1]<p["requested"]:
                    self.forget(n)
                    return
            finally:proc.close()
            p.update(pid=pid,settle=now+6)
        if p["pid"]!=pid:
            self.forget(n)
            return
        if now<p["settle"] or not s.get("playing"):return
        logs=[] if s.get("server") else api("logs/script"+suffix)["logs"]
        op=decide(s,logs,n,False)
        current=api("status"+suffix)
        if observe(current,n,True)!="restore" or decide(current,logs,n,False)!=op or self.stopped():return
        if op=="relogin" and not p["relog"]:
            p.update(relog=True,settle=now+15)
            api("player/relogin"+suffix,{"server":"Gravelyn"})
        elif op=="start":
            del self.pending[n]
            ok=api("scripts/start"+suffix,{"script":"Army/"+SCRIPT}).get("success")
            self.state(n,"Forge restored" if ok else "Forge start rejected")

    def tick(self,now):
        tabs=api("fleet/status")["tabs"]
        events=parent_map=None
        # No initial launch list. An absent account with no tracked process is ignored.
        for n in ROSTER:
            if self.stopped():break
            try:
                matches=[t for t in tabs if t.get("username","").casefold()==n]
                old=self.tracked.get(n)
                pending=self.pending.get(n)
                if len(matches)>1 or pending and now>pending["deadline"]:
                    self.forget(n)
                    continue
                if not matches:
                    if pending and pending["pid"] is not None:self.forget(n)
                    if not old:continue
                    if old.gone is None:old.gone=now
                    if now-old.gone>60 or old.gone-old.last>45:
                        self.forget(n)
                        self.state(n,"closed without confirmed crash, left closed")
                        continue
                    if not old.child.times()[1]:continue
                    if events is None:events=crash_events()
                    reason=old.cause(events)
                    if reason:
                        self.launch(n,reason,now)
                        time.sleep(2)
                    continue
                t=matches[0]
                pid=int(t["pid"])
                if old and (old.child.key[0]!=pid or old.child.times()[1]):
                    self.forget(n)
                    old=None
                if pending and pending["pid"] not in (None,pid):
                    self.forget(n)
                    continue
                if not pending and (not t.get("script_running") or t.get("script_name")!=SCRIPT):
                    self.forget(n)
                    self.state(n,"idle or other script, left alone")
                    continue
                suffix="?tab="+str(pid)
                s=api("status"+suffix)
                mode=observe(s,n,pending is not None)
                if mode=="watch":
                    self.pending.pop(n,None)
                    if not old:
                        if parent_map is None:parent_map=parents()
                        self.tracked[n]=Tracking(pid,parent_map.get(pid),now)
                    else:old.last,old.gone=now,None
                    self.state(n,"watching active Forge client")
                elif mode=="restore":self.restore(n,pid,suffix,s,now)
                else:
                    self.forget(n)
                    self.state(n,"left alone")
            except Exception as e:self.state(n,"client "+type(e).__name__)

    def close(self):
        for n in list(self.tracked):self.forget(n)

def supervise(hours):
    import msvcrt
    if STOP.exists():
        print("Recovery disabled by STOP-Recovery.txt")
        return
    until=time.monotonic()+hours*3600
    with (ROOT/"Recovery.lock").open("a+b") as guard:
        msvcrt.locking(guard.fileno(),msvcrt.LK_NBLCK,1)
        watch=Supervisor(lambda:STOP.exists() or time.monotonic()>=until)
        emit("*",f"crash-only monitoring started {hours}h")
        try:
            while not watch.stopped():
                try:watch.tick(time.monotonic())
                except Exception as e:watch.state("*","manager "+type(e).__name__)
                for _ in range(10):
                    if watch.stopped():break
                    time.sleep(1)
        finally:
            watch.close()
            emit("*","ended")

if __name__=="__main__":
    raise SystemExit("Retired. Use Crash-only recovery in Nachtua Manager Options.")
