"""Stage only the dependencies of Nachtborn that transitively import CoreBots.
Run against a copy of Scripts. This command only writes the specified output tree.
Keep the private core files and the matching Tower adapter together.
"""
from pathlib import Path
import argparse,re

INCLUDE=re.compile(r"(?im)^([ \t]*//cs_include[ \t]+Scripts/)([^\r\n]+?\.cs)[ \t]*\r?$")
PRIVATE="NachtuaCore/"
CACHE=PRIVATE+"Includes/"
PIN={"corebots.cs":PRIVATE+"NachtuaCore.cs","corestory.cs":PRIVATE+"NachtuaStory.cs"}

def generate(source, pinned, output):
    source,pinned,output=map(lambda p:Path(p).resolve(),(source,pinned,output))
    if output==source or output.is_relative_to(source):
        raise ValueError("Use a separate staging directory.")
    def read(f):return f.read_text(encoding="utf-8-sig")
    def write(k,value):
        p=(output/k).resolve()
        if not p.is_relative_to(output):raise ValueError(k)
        p.parent.mkdir(parents=True,exist_ok=True)
        p.write_text(value,encoding="utf-8",newline="\n")
    files={p.relative_to(source).as_posix().lower():p.relative_to(source).as_posix()
           for p in source.rglob("*.cs") if not p.is_relative_to(source/PRIVATE)}
    originals={v.lower():k for k,v in PIN.items()}
    def key(path):
        k=path.replace("\\","/").lower()
        if k.startswith(CACHE.lower()):k=k[len(CACHE):]
        return originals.get(k,k)
    starts={k for k in files if k.startswith("nachtborn/") or k in ("army/armyassist.cs","army/forgearmynacht.cs")}
    if not {"nachtborn/nachtbornsession.cs","army/armyassist.cs"}<=starts:raise ValueError("Missing entry files")
    todo=sorted(starts)
    code,edges={},{}
    adapters={"story/towerofdoom.cs":"Includes/Story/TowerOfDoom.cs",
                  "nachtsultras/nachtuaultracore.cs":"Includes/NachtsUltras/NachtuaUltraCore.cs"}
    while todo:
        k=todo.pop()
        if k in code:continue
        if k in adapters and (pinned/adapters[k]).exists():
            value=read(pinned/adapters[k])
        else:
            value=read(pinned/Path(PIN[k]).name if k in PIN else source/files[k])
        if k=="nachtsultras/nachtuaultracore.cs" and "army/forgearmynacht.cs" in starts and "public bool SkillEngineActive" not in value:
            raise ValueError("Forge Army requires the matching private NachtuaUltraCore with SkillEngineActive")
        code[k]=value
        edges[k]={key(m[2]) for m in INCLUDE.finditer(value)}
        todo.extend(edges[k])
    needs=set(PIN)
    while True:
        more={k for k,deps in edges.items() if deps & needs}-needs
        if not more:break
        needs.update(more)
    private={k:PIN.get(k,CACHE+files[k]) for k in needs-starts}
    for k in sorted(needs):
        def directive(m):
            dep=key(m[2])
            return m[1]+private.get(dep,files[dep])
        text=INCLUDE.sub(directive,code[k])
        if k in private and k not in PIN:
            # Include-only copies must not be advertised as new farming entries.
            text=re.sub(r"(?im)^[ \t]*name:[^\n]*","name: null",text,count=1) if re.search(r"(?im)^[ \t]*name:",text[:450]) else "/*\nname: null\n*/\n"+text
        write(private.get(k,files[k]),text)
    print(f"{len(needs & starts)} opted-in sources, {len(private)} private includes, {len(code)-len(needs)} unchanged dependencies")
if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("scripts",type=Path)
    parser.add_argument("output",type=Path)
    parser.add_argument("--pinned",type=Path,default=Path(__file__).resolve().parents[2]/"NachtsUltras-ClassData/working/NachtuaCore")
    args=parser.parse_args()
    generate(args.scripts,args.pinned,args.output)
