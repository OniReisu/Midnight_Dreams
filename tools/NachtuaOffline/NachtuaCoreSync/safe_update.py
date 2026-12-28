"""Protected AUQW updates. All writers share NachtuaCoreSync's process lock."""
from pathlib import Path
import os,sys,json,tempfile,zipfile,datetime,re,subprocess,shutil,io,uuid,contextlib
from urllib.request import urlopen
from urllib.parse import quote
from concurrent.futures import ThreadPoolExecutor
sys.path.insert(0,str(Path(__file__).resolve().parent))
from sync import Sync,PAIRS,PRIVATE,Review,atomic,exclusive,digest,merge,normalized,pack,unpack,check_files,protect

HOME=Path(__file__).resolve().parent
REPO="https://raw.githubusercontent.com/auqw/Scripts/refs/heads/Skua/"
ARCHIVED_ARMY=frozenset(['army/armyfarmvoidauras.cs', 'army/armyspiritorbs.cs', 'army/badges/touchmass.cs', 'army/classes/armylr.cs', 'army/dailies/theencroachingshadows.cs', 'army/dailies/wrongturnatvoidbuquerque.cs', 'army/farm/armyleveling.cs', 'army/farm/armylichwargoldxp[mem].cs', 'army/farm/armyprismatas.cs', 'army/farm/armysevencircleswar.cs', 'army/farm/armywarmap.cs', 'army/oneclient/accsforall.cs', 'army/oneclient/allbankallitems.cs', 'army/oneclient/alldailies.cs', 'army/oneclient/allrankallclasses.cs', 'army/oneclient/eldersblood.cs', 'army/oneclient/generatequeuedoneclientscript.cs', 'army/oneclient/oneclienttemplate.cs', 'army/oneclient/tagallaccounts.cs', 'army/oneclient/wheelofdoom.cs', 'army/template.cs'])
def checked(k):
    if not k.endswith('.cs') or any(not p or p.endswith(('.',' ')) or re.search(r'[\\:*?"<>|\x00-\x1f]',p)
            or re.match(r'^(con|prn|aux|nul|com\d|lpt\d)(\.|$)',p,re.I) for p in k.split('/')):
        raise Review("Invalid script path "+k)
    return k

def snapshot(root):
    files={}
    for p in root.rglob('*'):
        if p.is_symlink() or p.is_junction(): raise Review(f"Linked path {p}")
        if p.is_file():files[p.relative_to(root).as_posix()]=p.read_bytes()
    return files

def combine(k,bases,local,incoming,git,work):
    if local is None or local==incoming:return incoming
    if k not in bases:raise Review("Untracked local file would be overwritten: "+k)
    if local==bases[k]:return incoming
    return merge(git,work,bases[k],local,incoming,Path(k).name)

def recover(home,root):
    pending=home/'update-pending.zip'
    if not pending.exists():return
    saved=unpack(pending.read_bytes())
    conflicts=[]
    for k,expected in json.loads(saved['changes.json']).items():
        parent,name=k.split('/',1)
        path=(root if parent=='Scripts' else home)/name
        old=saved.get('before/'+k)
        now=path.read_bytes() if path.exists() else None
        if old==now:continue
        if now is None or digest(now)!=expected:
            conflicts.append(k)
            continue
        if old is None:path.unlink()
        else:atomic(path,old)
    if conflicts:raise Review("Concurrent edit during rollback, kept journal: "+', '.join(conflicts))
    pending.unlink()

def publish(home,root,before,changes,metadata,validate,post):
    stamp=datetime.datetime.now().strftime('%Y%m%d-%H%M%S')+'-'+uuid.uuid4().hex[:6]
    backup=home/'backups'/('Scripts-'+stamp+'.zip')
    saved={'Scripts/'+k:b for k,b in before.items()}
    edits={'Scripts/'+k:v for k,v in changes.items()}|{'State/'+k:v for k,v in metadata.items()}
    for k in metadata:
        if (home/k).is_file():saved['State/'+k]=(home/k).read_bytes()
    atomic(backup,pack(saved))
    if unpack(backup.read_bytes())!=saved:raise Review('Backup verification failed')
    validate()
    current=snapshot(root)
    # Compiled script caches can change while clients are playing.
    stable=lambda files:{k:v for k,v in files.items() if not k.lower().startswith('cached-scripts/')}
    if stable(current)!=stable(before):raise Review('Scripts changed during staging, retry')
    pending=home/'update-pending.zip'
    journal={'before/'+k:saved[k] for k in edits if k in saved}
    journal['changes.json']=json.dumps({k:digest(v) for k,v in edits.items()}).encode()
    atomic(pending,pack(journal))
    try:
        for k,v in edits.items():
            area,name=k.split('/',1)
            path=(root if area=='Scripts' else home)/name
            if (path.read_bytes() if path.exists() else None)!=saved.get(k):raise Review('Concurrent edit to '+k)
            atomic(path,v)
            if path.read_bytes()!=v:raise Review('Readback mismatch '+k)
        post()
        if stable(snapshot(root))!=stable(before|changes):raise Review('Post-install verification failed')
        pending.unlink()
    except BaseException:
        recover(home,root)
        raise
    return backup

def validate(home,work,tree,targets):
    stage=work/'Scripts'
    for k,b in tree.items():
        if k.lower().endswith('.cs') and not k.lower().startswith("cached-scripts/"):
            p=stage/k
            p.parent.mkdir(exist_ok=True,parents=True)
            p.write_bytes(b)
    roots=set(targets)|{k for k in tree if k.endswith('.cs') and (k.startswith("Nachtborn/") or
         (k.startswith('NachtsUltras/') and '/test/' not in k.lower() and k.endswith('Nacht.cs')))}
    roots.update(['Army/ArmyAssist.cs','Army/ArmyCoordinator.cs','Army/ForgeArmyNacht.cs',
                  'Dailies/MineCrafting.cs','Good/BLoD/1SanctifiedLightofDestiny.cs','Other/FarmJoeKits/FarmerJoeOptimized.cs'])
    entries=work/'entries.json'
    entries.write_text(json.dumps(sorted(roots)))
    sdk=Path(os.environ['LOCALAPPDATA'])/'Nachtua-dotnet'
    tool=home/'validator'
    from sync import installed_assemblies
    assemblies=installed_assemblies()
    cmd=[str(sdk/'dotnet.exe'),str(tool/'Offline.dll'),str(tool),str(stage),'unused',str(assemblies),str(sdk),'load']
    res=subprocess.run(cmd,cwd=work,env=dict(os.environ,NACHT_UPDATE_ENTRIES=str(entries),DOTNET_PROCESSOR_COUNT='3'),
                       capture_output=True,timeout=480)
    log=res.stdout+res.stderr
    atomic(home/'last-validation.log',log)
    if res.returncode or f"Loaded {len(roots)}/{len(roots)} graphs.".encode() not in log:
        raise Review('Staging failed. See '+str(home/'last-validation.log'))
    return log.decode(errors='replace').strip().splitlines()[-1]

def fetch(pair):
    k,h=pair
    with urlopen(REPO+quote(k,safe='/'),timeout=30) as r:data=r.read()
    if digest(data)!=h:raise Review('Catalogue changed during download: '+k)
    return k,data

def run(home,request):
    cfg=json.loads((home/'config.json').read_bytes())
    root=Path(cfg['scripts'])
    mode=request['mode']
    if mode not in ('preview','apply','reset'):raise Review('Unknown command')
    sync=Sync(home,root,cfg['git'])
    with exclusive(home/'sync.lock'):
        recover(home,root)
        sync.recover()
        before=snapshot(root)
        bases=unpack((home/'stock.zip').read_bytes())
        old=sync.basefiles()
        local=sync.private()
        paths={k.lower():k for k in before}
        wanted={}
        notes=[]
        for rec in request['files']:
            k=checked(rec['path'])
            if paths.get(k.lower(),k)!=k:raise Review('Path case collision: '+k)
            h=rec['sha256'].lower()
            if not re.fullmatch('[a-f0-9]{64}',h):raise Review('Missing SHA-256: '+k)
            if k.casefold() in ARCHIVED_ARMY and k.casefold() not in paths:
                notes.append('Keep archived '+k)
                continue
            data=before.get(k)
            changed=data is not None and digest(data)!=h
            modified=data is not None and data!=bases.get(k)
            if not changed and data is not None:continue
            if k.split('/')[0].lower() in ('nachtuacore','nachtsultras','nachtborn','archived') or (data is not None and k not in bases):
                notes.append("Blocked private path "+k)
                if mode!='preview':raise Review(notes[-1])
                continue
            if modified and digest(bases[k])==h:
                notes.append('Keep local edit '+k)
                continue
            wanted[k]=h
            notes.append(('Merge local changes ' if modified or k=='CoreBots.cs' else 'Add ' if data is None else 'Update ')+k)
        if any(k in PAIRS for k in wanted):notes.append('Verify private core merge and AFK handler')
        if mode=='preview':
            atomic(home/'preview.txt',('\n'.join(notes) or 'Up to date').encode())
            return '\n'.join(notes) or 'Up to date'
        patches={}
        if request.get('maintenance') is True:
            for f in (home/'patches').rglob('*.cs'):
                k=checked(f.relative_to(home/'patches').as_posix())
                if k not in before or k in wanted:raise Review('Check maintenance path: '+k)
                patches[k]=f.read_bytes()
        if not wanted and not patches:return 'No upstream changes. Local edits retained.'
        with ThreadPoolExecutor(max_workers=5) as workers:
            fetched=dict(workers.map(fetch,wanted.items()))
        with tempfile.TemporaryDirectory(dir=home,prefix='safe-') as tmp:
            work=Path(tmp)
            changes=dict(patches)
            for k,new in fetched.items():
                proposed=combine(k,bases,before.get(k),new,sync.git,work)
                if k=='CoreBots.cs':proposed=protect(before[k],proposed)
                changes[k]=proposed
                bases[k]=new
            nextcore={k:changes.get(k,before[k]) for k in PAIRS}
            private={pr:merge(sync.git,work,old[st],local[pr],nextcore[st],pr) for st,pr in PAIRS.items()}
            private['NachtuaCore.cs']=protect(local['NachtuaCore.cs'],private['NachtuaCore.cs'])
            check_files(private)
            for k,data in private.items():
                if data!=local[k]:changes[PRIVATE+'/'+k]=data
            staged=before|changes
            receipts={k:[digest(base),digest(staged[k])] for k,base in bases.items() if k in staged and staged[k]!=base}
            metadata={'stock.zip':pack(bases),'accepted.zip':pack(nextcore),'installed.json':json.dumps(receipts).encode()}
            summary=[]
            def pre():
                summary.append(validate(home,work,staged,changes))
                if sync.basefiles()!=old:raise Review('Baseline changed during validation')
            def post():
                if sync.basefiles()!=sync.current():raise Review('Private baseline mismatch')
                check_files(sync.private())
                if sync.private()!=private:raise Review('Private core mismatch')
                if protect(before['CoreBots.cs'],sync.current()['CoreBots.cs'])!=sync.current()['CoreBots.cs']:raise Review('AFK handler lost')
            saved=publish(home,root,before,changes,metadata,pre,post)
            report=dict(at=datetime.datetime.now().astimezone().isoformat(),backup=str(saved),catalog=list(wanted),validation=summary,
                        changes={k:[digest(before[k]) if k in before else None,digest(v)] for k,v in changes.items()})
            atomic(home/'last-update.json',json.dumps(report,indent=2).encode())
            return f"Verified {len(wanted)} catalogue files and {len(changes)} installed changes. Backup {saved.name}"

if __name__=='__main__':
    try:print(run(HOME,json.load(sys.stdin)))
    except Exception as e:
        print('Update stopped. '+str(e),file=sys.stderr)
        sys.exit(1)

