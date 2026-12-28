"""Collect Forge Army travel and failure diagnostics from the local manager only."""
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime
from urllib.request import urlopen
import os, json, re, time, argparse

ROOT=Path(os.environ["APPDATA"])/"VibeSkua/options/Army/ForgeArmy/E882EFEEB03C/8008"
MATCH=re.compile(r"^\[Forge Army\] (?:Follow |Jump |Join |ChangeRoom |Could not reach |Released |Helping |Rotation |.*Rejoin)|\b(?:fatal|unhandled exception|failed to join|cannot join|could not join|error joining|join failed|join timeout|script ran for|bot stopped successfully)\b|/join\b|\b\w+Exception:",re.I)
PRIVATE=re.compile(r"password|authorization|cookie|bearer|access.token|session.id|[?&]\w+=",re.I)

def get(endpoint):
    with urlopen("http://127.0.0.1:8088/api/"+endpoint,timeout=6) as r:
        return json.load(r)

def tail(tab):
    try:
        return [x[:240] for x in get("logs/script?tab="+str(int(tab["pid"])))["logs"]
                if isinstance(x,str) and MATCH.search(x) and not PRIVATE.search(x)]
    except Exception as e:
        return type(e).__name__

def main(minutes):
    path=ROOT/"Forge-join-watch.jsonl"
    prev={}
    end=time.monotonic()+minutes*60
    with path.open("a",encoding="utf-8",buffering=1) as out,ThreadPoolExecutor(max_workers=2) as pool:
        def emit(**row):
            out.write(json.dumps(dict(time=str(datetime.now())[:19],**row))+"\n")
        emit(event="monitor started",minutes=minutes)
        while time.monotonic()<end:
            try:
                members=json.loads((ROOT/"progress.json").read_text(encoding="utf-8-sig"))["People"]
                tabs={t["username"].lower():t for t in get("fleet/status")["tabs"]}
                tasks={n:pool.submit(tail,t) for n,t in tabs.items() if t["script_name"]=="ForgeArmyNacht.cs"}
                for member in members:
                    n=member["Name"].lower()
                    t=tabs.get(n,{})
                    state="offline" if not t else "inactive" if n not in tasks or not t["script_running"] else member["State"]
                    curr=(t.get("pid"),state,member["RoomMap"],member["Task"])
                    old,history=prev.get(n,(None,[]))
                    lines=tasks[n].result() if n in tasks else []
                    if isinstance(lines,str):
                        emit(account=n,event="log read error",error=lines)
                        lines=history
                    if old and old[0]!=curr[0]:
                        history=[]
                    overlap=next((k for k in range(min(len(history),len(lines)),0,-1) if history[-k:]==lines[:k]),0)
                    if old!=curr or lines[overlap:]:
                        emit(account=n,pid=curr[0],state=state,map=curr[2],task=curr[3],entries=lines[overlap:])
                    prev[n]=(curr,lines)
            except Exception as e:
                emit(event="monitor read error",error=type(e).__name__)
            time.sleep(min(25,max(0,end-time.monotonic())))
        emit(event="monitor ended")

if __name__=="__main__":
    p=argparse.ArgumentParser()
    p.add_argument("--minutes",type=int,default=540)
    main(p.parse_args().minutes)
