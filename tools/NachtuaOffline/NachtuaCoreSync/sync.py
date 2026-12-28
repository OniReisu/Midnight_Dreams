"""User-local NachtuaCore updater. The updater consumes installed files only."""
from pathlib import Path
import argparse, contextlib, datetime, hashlib, io, json, os, re, subprocess, tempfile, zipfile

PAIRS = {"CoreBots.cs":"NachtuaCore.cs", "CoreStory.cs":"NachtuaStory.cs"}
HOOKS = {"NachtuaCore.cs":10,"NachtuaStory.cs":2}
PRIVATE = "NachtuaCore"
HOME = Path(__file__).resolve().parent

class Review(Exception):
    """A merge that must not be installed without review."""

def digest(data):
    return hashlib.sha256(data).hexdigest()

def token(files):
    return digest(json.dumps({k:digest(v) for k,v in files.items()},sort_keys=True).encode())

def stamp():
    return datetime.datetime.now().astimezone().isoformat(timespec="seconds")

def atomic(path, data):
    path.parent.mkdir(parents=True,exist_ok=True)
    with tempfile.NamedTemporaryFile(dir=path.parent,prefix=".sync-",suffix=".tmp",delete=False) as f:
        temp=Path(f.name)
        f.write(data)
        f.flush()
        os.fsync(f.fileno())
    try:
        os.replace(temp,path)
    finally:
        temp.unlink(missing_ok=True)

def pack(files):
    blob=io.BytesIO()
    with zipfile.ZipFile(blob,"w",zipfile.ZIP_DEFLATED) as z:
        for k,v in files.items(): z.writestr(k,v)
    return blob.getvalue()

def unpack(data):
    with zipfile.ZipFile(io.BytesIO(data)) as z:
        return {k:z.read(k) for k in z.namelist()}

def normalized(b):
    return b.decode("utf-8-sig").replace("\r\n","\n").encode("utf-8")

def protect(previous,candidate):
    """Preserve the verified local AFK handler even when the accepted source also contained it."""
    signature=b'Nacht patch: clear the AFK flag'
    if signature not in previous:return candidate
    pattern=rb'(?m)^ +// Nacht patch: clear the AFK flag[^\n]*\n +b\.Send\.Packet\("%xt%zm%afk%1%false%"\);\n +Logger\("afk handler: cleared AFK flag instead of logging out"\);'
    block=re.findall(pattern,normalized(previous))
    if len(block)!=1:raise Review('AFK guard needs review')
    raw=normalized(candidate)
    replace=b'\n'.join(b' '*36+line for line in (
        b'Logger("300000 milisecond afk handler turned on, send logs");',
        b'b.Options.AutoRelogin = true;',b'b.Servers.Logout();',
        b'Logger("corebots.cs afk handler logged out");'))
    if raw.count(block[0])==1 and replace not in raw:return candidate
    if raw.count(replace)!=1 or signature in raw:raise Review('Upstream AFK handler changed. Review required.')
    nl=b'\r\n' if b'\r\n' in candidate else b'\n'
    return candidate.replace(replace.replace(b'\n',nl),block[0].replace(b'\n',nl))

def check_files(files):
    for k,n in HOOKS.items():
        text=normalized(files[k]).decode()
        if text.count("HuntObserver?.Invoke(")!=n or re.search(r"(?m)^(<<<<<<<|=======|>>>>>>>)( |$)",text):
            raise Review(f"Missing or duplicate recovery hook, or conflict marker in {k}")
        if k=="NachtuaCore.cs" and ("[System.ThreadStatic]" not in text or " HuntObserver;" not in text):
            raise Review("The per-thread recovery callback is missing")
        if k=="NachtuaStory.cs" and "//cs_include Scripts/NachtuaCore/NachtuaCore.cs" not in text:
            raise Review("Private story dependency lost")
        if re.search(r"(?im)^\s*//cs_include\s+Scripts[/\\]Core(Bots|Story)\.cs",text):
            raise Review(f"Stock core import in {k}")

def merge(git, work, base, local, new, key):
    if normalized(base)==normalized(new):
        return local
    for tag,data in (("local",local),("base",base),("incoming",new)):
        (work/tag).write_bytes(normalized(data))
    result=subprocess.run([str(git),"merge-file","-p","--diff3","local","base","incoming"],
                          cwd=work,capture_output=True,timeout=45)
    if result.returncode:
        if 1<=result.returncode<=127:
            (work/(key+".conflict.txt")).write_bytes(result.stdout)
            raise Review(f"Overlapping changes in {key}. Review the conflict file.")
        raise RuntimeError(result.stderr.decode(errors="replace")[:500])
    # Preserve the editor's UTF-8 BOM and newline style on a successful merge.
    out=result.stdout
    if b"\r\n" in local: out=out.replace(b"\n",b"\r\n")
    return (b"\xef\xbb\xbf" if local.startswith(b"\xef\xbb\xbf") else b"")+out

SHARED = ("NachtRoster.cs","NachtClassCodes.cs","NachtArmyLive.cs","NachtFarmBuffs.cs","NachtsUltras/NachtuaJoeCycle.cs")
def check_tree(tree):
    # No include in the opt-in closure may escape to the stock tree.
    for k,v in tree.items():
        for dep in re.findall(r"(?im)^[ \t]*//cs_include[ \t]+([^\r\n]+)",v.decode("utf-8-sig")):
            dep=dep.strip().replace("\\","/").casefold()
            if dep in {"scripts/"+k.casefold() for k in SHARED} and dep[8:] in {k.casefold() for k in tree}:
                continue
            if not dep.startswith(("scripts/nachtborn/","scripts/army/","scripts/nachtuacore/")) or ".." in dep.split("/"):
                raise Review(f"Non-private dependency in {k}: {dep}")

def installed_assemblies():
    local=Path(os.environ["LOCALAPPDATA"])
    for package in ("Nachtua","VibeSkua"):
        folder=local/package/"current"
        if (folder/"Nachtua.Manager.exe").is_file():
            if not (folder/"Assemblies/Skua.Core.dll").is_file():
                raise Review("Missing client assemblies in "+package)
            return folder/"Assemblies"
    raise Review("No installed Nachtua Manager found")

def validate(home,work,tree):
    check_tree(tree)
    stage=work/"Scripts"
    for k,v in tree.items():
        f=stage/k
        f.parent.mkdir(parents=True,exist_ok=True)
        f.write_bytes(v)
    sdk=Path(os.environ["LOCALAPPDATA"])/"Nachtua-dotnet"
    assemblies=installed_assemblies()
    tool=home/"validator"
    env=dict(os.environ, DOTNET_NOLOGO="1",DOTNET_CLI_TELEMETRY_OPTOUT="1",DOTNET_PROCESSOR_COUNT="2", KEZEROTH_ONLY="0")
    cmd=[str(sdk/"dotnet.exe"),str(tool/"Offline.dll"),str(tool),str(stage),"unused",str(assemblies),str(sdk),"load"]
    entries=work/"entries.json"
    entries.write_text(json.dumps([k for k in tree if k.startswith("Nachtborn/") or k in ("Army/ArmyAssist.cs","Army/ArmyCoordinator.cs")]))
    env["NACHT_UPDATE_ENTRIES"]=str(entries)
    run=subprocess.run(cmd,cwd=work,env=env,capture_output=True,timeout=240)
    log=run.stdout+run.stderr
    (work/"validation.txt").write_bytes(log)
    match=re.search(rb"Loaded (\d+)/(\d+) graphs\.",log)
    count=sum(k.startswith("Nachtborn/") or k in ("Army/ArmyAssist.cs","Army/ArmyCoordinator.cs") for k in tree)
    if run.returncode or not match or int(match[1])!=count or int(match[2])!=count or count<90:
        raise Review("Offline compilation or dependency load failed. See validation.txt")
    return log.decode(errors="replace").strip().splitlines()[-1]

class Sync:
    def __init__(self,home,root,git,validator=validate):
        self.home=Path(home)
        self.root=Path(root)
        self.git=git
        self.validate=validator
        self.base=self.home/"accepted.zip"
        self.status=self.home/"status.json"
        self.journal=self.home/"pending.zip"

    def report(self,state,detail,**extra):
        entry=dict(at=stamp(),state=state,detail=detail,**extra)
        atomic(self.status,json.dumps(entry,indent=2).encode())
        with (self.home/"history.jsonl").open("a",encoding="utf-8") as f:
            f.write(json.dumps(entry)+"\n")
        return entry

    def current(self):
        return {k:(self.root/k).read_bytes() for k in PAIRS}

    def private(self):
        return {k:(self.root/PRIVATE/k).read_bytes() for k in PAIRS.values()}

    def tree(self):
        files=list((self.root/"Nachtborn").rglob("*.cs"))+list((self.root/PRIVATE).rglob("*.cs"))
        files.extend(self.root/"Army"/f for f in ("ArmyAssist.cs","ArmyCoordinator.cs"))
        files.extend(self.root/f for f in SHARED if (self.root/f).is_file())
        return {p.relative_to(self.root).as_posix():p.read_bytes() for p in files}

    def basefiles(self):
        if not self.base.is_file(): raise RuntimeError("Missing trusted baseline. Restore accepted.zip or rerun the installer.")
        data=unpack(self.base.read_bytes())
        if set(data)!=set(PAIRS):raise RuntimeError("Invalid baseline")
        return data

    def recover(self):
        if not self.journal.exists():return
        saved=unpack(self.journal.read_bytes())
        if self.base.read_bytes()!=saved["after.zip"]:
            if self.base.read_bytes()!=saved["before.zip"]:raise RuntimeError("Baseline changed during recovery")
            for k in PAIRS.values():
                f=self.root/PRIVATE/k
                current=f.read_bytes()
                if current==saved["before/"+k]:continue
                if current!=saved["after/"+k]:raise RuntimeError(f"Manual edit to {k} during recovery. Keeping pending.zip")
                atomic(f,saved["before/"+k])
        self.journal.unlink()

    def publish(self,old,new,local,candidate,tree,work):
        if self.current()!=new or self.tree()!=tree or self.basefiles()!=old:
            raise RuntimeError("Scripts changed during validation. Retry with a fresh snapshot.")
        before=self.base.read_bytes()
        after=pack(new)
        saved={"before.zip":before,"after.zip":after}
        for k in local:
            saved["before/"+k]=local[k]
            saved["after/"+k]=candidate[k]
        journal=pack(saved)
        archive=self.home/"backups"/(work.name+".zip")
        atomic(archive,journal)
        atomic(self.journal,journal)
        try:
            for k in local:
                path=self.root/PRIVATE/k
                if path.read_bytes()!=local[k]:raise RuntimeError(f"Concurrent edit to {k}")
                if candidate[k]!=local[k]:atomic(path,candidate[k])
            if self.private()!=candidate or self.current()!=new:raise RuntimeError("Concurrent change while publishing")
            atomic(self.base,after)
        finally:
            self.recover()
        return str(archive)

    def run(self,verify=False):
        self.recover()
        old=self.basefiles()
        new=self.current()
        local=self.private()
        prev=json.loads(self.status.read_bytes()) if self.status.exists() else {}
        if old==new and not verify:
            if prev.get("state") in ("review","error"):
                return self.report("current","Upstream matches the accepted baseline again.")
            return {"state":"current","detail":"No upstream content change."}
        tree=self.tree()
        key=token(dict(tree,**old,**{"new/"+k:v for k,v in new.items()}))
        if prev.get("state")=="review" and prev.get("key")==key and not verify:return prev
        with tempfile.TemporaryDirectory(prefix="sync-",dir=self.home) as tmp:
            work=Path(tmp)
            try:
                if any(tree[PRIVATE+"/"+k]!=local[k] for k in local):
                    raise RuntimeError("Private file changed during snapshot")
                merged={pr:merge(self.git,work,old[st],local[pr],new[st],pr) for st,pr in PAIRS.items()}
                merged["NachtuaCore.cs"]=protect(local["NachtuaCore.cs"],merged["NachtuaCore.cs"])
                check_files(merged)
                proposed=tree|{PRIVATE+"/"+k:v for k,v in merged.items()}
                result=self.validate(self.home,work,proposed)
            except Review as e:
                folder=self.home/"review"/key[:16]
                for f in work.glob("*.txt"):atomic(folder/f.name,f.read_bytes())
                atomic(folder/"inputs.zip",pack({"accepted/"+k:v for k,v in old.items()}|
                    {"incoming/"+k:v for k,v in new.items()}|{"local/"+k:v for k,v in local.items()}))
                return self.report("review",str(e),key=key,folder=str(folder))
            if old==new:
                return self.report("current",result,upstream=token(old))
            saved=self.publish(old,new,local,merged,tree,work)
            return self.report("updated",result,backup=saved,upstream=token(new),
                               changed=[k for k in local if local[k]!=merged[k]])

@contextlib.contextmanager
def exclusive(path):
    import msvcrt
    with path.open("a+b") as f:
        f.seek(0)
        msvcrt.locking(f.fileno(),msvcrt.LK_NBLCK,1)
        try:yield
        finally:
            f.seek(0)
            msvcrt.locking(f.fileno(),msvcrt.LK_UNLCK,1)

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("--verify",action="store_true",help="Run the checks even if no changes were found.")
    args=parser.parse_args()
    settings=json.loads((HOME/"config.json").read_bytes())
    service=Sync(HOME,settings["scripts"],settings["git"])
    with exclusive(HOME/"sync.lock"):
        if (HOME/"update-pending.zip").exists():
            import sys
            sys.path.insert(0,str(HOME))
            from safe_update import recover
            recover(HOME,service.root)
        try:
            status=service.run(args.verify)
        except Exception as e:
            status=service.report("error",str(e))
        print(json.dumps(status,indent=2))
        return {"review":2,"error":1}.get(status["state"],0)

if __name__=="__main__":
    raise SystemExit(main())
