"""Install the user-local merge tool and validator, leaving the Scripts tree alone."""
import argparse, json, shutil, os
from pathlib import Path
from sync import Sync, atomic, pack, check_files, PAIRS, PRIVATE

def install(root,home,git,validator,imports):
    src=Path(__file__).resolve().parent
    home.mkdir(parents=True,exist_ok=True)
    if not Path(git).is_file():raise FileNotFoundError(git)
    cfg=home/"config.json"
    if cfg.exists() and Path(json.loads(cfg.read_bytes())["scripts"]).resolve()!=root.resolve():
        raise RuntimeError("This installation already tracks a different Scripts tree.")
    service=Sync(home,root,git)
    if not service.base.exists():
        # Bootstrap only when both private files are exactly the reviewed patches on the stock sources.
        import difflib
        private=service.private()
        check_files(private)
        stock=service.current()
        for st,pr in PAIRS.items():
            upstream=stock[st].decode("utf-8-sig").splitlines()
            local=private[pr].decode("utf-8-sig").replace("Scripts/NachtuaCore/NachtuaCore.cs","Scripts/CoreBots.cs").splitlines()
            edits=[(op,local[j:y]) for op,i,x,j,y in difflib.SequenceMatcher(None,upstream,local,autojunk=False).get_opcodes() if op!="equal"]
            for op,block in edits:
                if op!="insert" or any(line.strip() and not ("HuntObserver" in line or
                   line.strip().startswith("// Optional per-script hook.") or
                   line.strip() in ("break;","if (neededItems.Count > 0)")) for line in block):
                    raise RuntimeError("Unrecognized bootstrap delta for "+pr+". Supply its trusted vanilla baseline.")
        atomic(service.base,pack(stock))
    else:
        service.basefiles()
    for file in ["Offline.dll","Offline.deps.json","Offline.runtimeconfig.json","Microsoft.CodeAnalysis.dll","Microsoft.CodeAnalysis.CSharp.dll","Newtonsoft.Json.dll"]:
        atomic(home/"validator"/file,(validator/file).read_bytes())
    atomic(home/"validator/Skua.Core/AppStartup/Services.cs",imports.read_bytes())
    atomic(cfg,json.dumps({"scripts":str(root.resolve()),"git":str(git)},indent=2).encode())
    atomic(home/"sync.py",(src/"sync.py").read_bytes())

if __name__=="__main__":
    p=argparse.ArgumentParser()
    p.add_argument("--home",type=Path,default=Path(os.environ["LOCALAPPDATA"])/"NachtuaCoreSync")
    p.add_argument("--scripts",type=Path,default=Path(os.environ["APPDATA"])/"VibeSkua/Scripts")
    args=p.parse_args()
    tools=Path(__file__).resolve().parents[1]
    install(args.scripts,args.home,shutil.which("git"),tools/"bin/Debug/net10.0",tools.parents[1]/"Skua.Core/AppStartup/Services.cs")
    print("Installed",args.home)
