"""Read-only local watch of the Forge Army queue and script logs."""
import argparse
import collections
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime
import json
import os
from pathlib import Path
import time
from urllib.request import urlopen


def read_json(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def get(endpoint):
    with urlopen("http://127.0.0.1:8088/api/" + endpoint, timeout=8) as r:
        return json.load(r)


def inspect(tab):
    if not tab or not tab["script_running"] or tab["script_name"] != "ForgeArmyNacht.cs":
        return "Forge stopped", ""
    suffix = "?tab=" + str(int(tab["pid"]))
    try:
        s = get("status" + suffix)
        if s["username"].casefold() != tab["username"].casefold():
            return "Client changed", ""
        logs = get("logs/script" + suffix)["logs"]
        event = next((l for l in reversed(logs) if l.startswith("[Forge Army]") and
                      any(k in l for k in ("unchanged at", "Could not reach", "Deferred.", " Unlocked", "Bank transfer unconfirmed"))), "")
        return f"{s['current_class']} / {s['map']} / {s['target_name'] or '-'} / {s['target_hp']:,} HP / {s['kills']} kills / {s['deaths']} deaths / {s['inventory_max']-s['inventory_used']} free", event[:180]
    except Exception as exc:
        return "Read error " + type(exc).__name__, ""


def snapshot(root, pool):
    board = read_json(root / "progress.json")
    tabs = {t["username"].casefold(): t for t in get("fleet/status")["tabs"]}
    members = sorted(board["People"], key=lambda p: p["Name"])
    futures = [pool.submit(inspect, tabs.get(p["Name"].casefold())) for p in members]
    rows = []
    for m, job in zip(members, futures):
        name = m["Name"]
        report = root / "Reports" / (name + ".txt")
        try:
            header = report.read_text(encoding="utf-8-sig").splitlines()[0]
            readiness = header.split("  |  ")[-1]
            if "/20)" in readiness:
                readiness = "Old 20-item scan. Refresh Forge."
        except (OSError, IndexError):
            readiness = "Waiting for scan"
        detail, event = job.result()
        state = m["State"] if time.time() - m["Pulse"]/1000 < 45 else "Stale"
        rows.append([name, readiness, state, m["Task"], detail, event])
    return rows


TRACKED=("Void Aura","Legion Token","Star Fragment","Dage's Scroll Fragment","Drakath Armor",
         "Drakath the Eternal","Eternity Blade","Living Star Defeated","Doom Heart","Key of Pride",
         "(Necro) Scroll of Dark Arts","Bones from the Void Realm","Blademaster Sword Scroll",
         "The Divine Will","Archfiend Essence Fragment","Ultimate Darkness Gem","Belrot the Fiend Essence",
         "Black Knight Essence","Chaos Vordred Essence","Tiger Leech Essence","Carnax Essence",
         "Creature Creation Essence","Astral Ephemerite Essence","Dai Tengu Essence",
         "Unending Avatar Essence","Void Dragon Essence")

def quantities(items):
    return {i["name"]:int(i["quantity"]) for i in items if i.get("name") in TRACKED}

def daily_note(bag,readiness):
    scrolls=bag.get("Dage's Scroll Fragment")
    if "Valiance" in readiness and scrolls is not None and scrolls<13 and not (
            bag.get("Drakath the Eternal") or bag.get("Drakath Armor")):
        return f"{scrolls}/13 Dage scrolls in bag for Drakath Armor. Check daily availability."
    return ""

def inventory(tab):
    suffix="?tab="+str(int(tab["pid"]))
    try:
        if get("status"+suffix)["username"].casefold()!=tab["username"].casefold():return None
        return quantities(get("inventory"+suffix)["items"])
    except (OSError,ValueError,KeyError,TypeError):
        return None

def material_report(root,pool,rows):
    tabs={t["username"].casefold():t for t in get("fleet/status")["tabs"]
          if t["script_name"]=="ForgeArmyNacht.cs" and t["script_running"]}
    jobs={n:pool.submit(inventory,tabs[n.casefold()]) for n,*_ in rows if n.casefold() in tabs}
    now=str(datetime.now())[:19]
    out=["# Forge materials", "", "Checked "+now+" on Gravelyn, group 8008.",
         "", "Only inventory is counted here. A dash means unobserved or outside the bag. Completed quests can consume materials.",
         "", "| Account | Void Auras | Legion Tokens | Star Fragments | Dage scrolls | Current task | Notes |",
         "|---|---:|---:|---:|---:|---|---|"]
    with (root/"Inventory.jsonl").open("a",encoding="utf-8") as log:
        for name,readiness,state,task,*_ in rows:
            bag=jobs[name].result() if name in jobs else None
            if bag is not None:
                log.write(json.dumps(dict(time=now,account=name,bag=bag))+"\n")
            note="No live inventory" if bag is None else daily_note(bag,readiness)
            values=[str((bag or {}).get(k,"—")) for k in TRACKED[:4]]
            out.append("| "+" | ".join([name,*values,task.replace("|","/"),note])+" |")
    tmp=root/"Forge-materials.tmp"
    tmp.write_text("\n".join(out)+"\n",encoding="utf-8")
    tmp.replace(root/"Forge-materials.md")

def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--minutes", type=int, default=60)
    p.add_argument("--group", default="E882EFEEB03C")
    p.add_argument("--materials-only",action="store_true")
    args = p.parse_args()
    root = Path(os.environ["APPDATA"])/"VibeSkua/options/Army/ForgeArmy"/args.group/"8008"
    path = root / "Forge-watch.md"
    end = time.monotonic() + args.minutes * 60
    with ThreadPoolExecutor(max_workers=3) as pool:
        while True:
            try:
                if args.materials_only:
                    with (root/"Forge-watch.jsonl").open(encoding="utf-8") as src:
                        rows=json.loads(collections.deque(src,maxlen=1)[0])["rows"]
                else:
                    rows = snapshot(root, pool)
                    lines = ["# Forge Army on Gravelyn", "", "Last check " + str(datetime.now())[:19] + " local time. Room 8008.",
                             "", "| Account | Forge | State | Assignment | Live client | Last recorded exception or unlock |",
                             "|---|---|---|---|---|---|"]
                    lines += ["| " + " | ".join(s.replace("|", "/").replace("\n"," ") for s in row) + " |" for row in rows]
                    with (root / "Forge-watch.jsonl").open("a", encoding="utf-8") as log:
                        log.write(json.dumps({"time": str(datetime.now())[:19], "rows": rows}) + "\n")
                    tmp = path.with_suffix(".tmp")
                    tmp.write_text("\n".join(lines)+"\n", encoding="utf-8")
                    tmp.replace(path)
                material_report(root,pool,rows)
            except (OSError, ValueError, KeyError) as exc:
                print(datetime.now(), type(exc).__name__, flush=True)
            remaining = end-time.monotonic()
            if remaining <= 0:
                return
            time.sleep(min(60, remaining))


if __name__ == "__main__":
    main()
