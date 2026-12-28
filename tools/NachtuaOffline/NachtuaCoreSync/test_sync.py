"""End-to-end sync tests. All writes land in a temporary tree."""
import json,os,shutil,tempfile
from pathlib import Path
from unittest.mock import patch
from sync import Sync, PRIVATE, check_files, validate, unpack, atomic

def tests():
    live=Path(os.environ["LOCALAPPDATA"])/"NachtuaCoreSync"
    cfg=json.loads((live/"config.json").read_bytes())
    live_root=Path(cfg['scripts'])
    with tempfile.TemporaryDirectory(prefix="nc-tests-") as temp:
        test=Path(temp)
        root=test/"Scripts"
        root.mkdir()
        shutil.copy2(live/"accepted.zip",test/"accepted.zip")
        for k,b in unpack((test/"accepted.zip").read_bytes()).items():(root/k).write_bytes(b)
        for k,b in Sync(live,live_root,cfg['git']).tree().items():
            path=root/k
            path.parent.mkdir(exist_ok=True,parents=True)
            path.write_bytes(b)
        def verify(home,work,tree):
            return validate(live,work,tree)
        s=Sync(test,root,cfg['git'],verify)
        local=root/PRIVATE/"NachtuaCore.cs"
        story=root/PRIVATE/"NachtuaStory.cs"
        stock=root/"CoreBots.cs"
        old=s.current()
        assert s.run()['state']=='current' and not s.status.exists()
        print('No-op passed')
        local.write_bytes(local.read_bytes()+b"\n// test private change\n")
        test_marker=b"    public int TestUpstreamProperty => 123;\n"
        stock.write_bytes(old["CoreBots.cs"].replace(b"    public int HuntDelay",test_marker+b"    public int HuntDelay",1))
        assert test_marker in stock.read_bytes()
        (root/"CoreStory.cs").write_bytes(old["CoreStory.cs"]+b"\n// test story update\n")
        protected=s.private()
        result=s.run()
        assert result['state']=='updated',result
        check_files(s.private())
        # The merger keeps each destination's native newline sequence.
        local_marker=test_marker.replace(b"\n",b"\r\n") if b"\r\n" in protected[local.name] else test_marker
        assert local_marker in local.read_bytes() and b'test private change' in local.read_bytes()
        assert b'test story update' in story.read_bytes()
        assert unpack(Path(result['backup']).read_bytes())['before/NachtuaCore.cs']==protected[local.name]
        assert s.run()['state']=='current' and s.basefiles()==s.current()
        print('Two-file update passed with independent private edit, all hooks, backup and compiled entry points')
        accepted=s.basefiles()
        local.write_bytes(local.read_bytes().replace(local_marker,local_marker.replace(b"123",b"456")))
        protected=s.private()
        stock.write_bytes(accepted["CoreBots.cs"].replace(test_marker,b"    public int TestUpstreamProperty => 321;\n"))
        result=s.run()
        assert result['state']=='review' and (Path(result['folder'])/'NachtuaCore.cs.conflict.txt').is_file(),result
        assert s.run()==result and s.private()==protected and s.basefiles()==accepted
        print('Conflict preserved local files and baseline, repeated conflict skipped')
        stock.write_bytes(b"this is deliberately invalid C#;\n"+accepted["CoreBots.cs"])
        result=s.run()
        assert result['state']=='review' and 'compilation' in result['detail'],result
        assert (Path(result['folder'])/'validation.txt').is_file()
        assert s.private()==protected and s.basefiles()==accepted
        print('Compiler rejected invalid update without changing either file')
        stock.write_bytes(b"// another change\n"+accepted["CoreBots.cs"])
        (root/"CoreStory.cs").write_bytes(accepted["CoreStory.cs"]+b"\n// another change\n")
        s.validate=lambda *_:"simulated validation"
        def interrupted(p,b):
            if p==story:raise PermissionError('synthetic write failure')
            atomic(p,b)
        with patch("sync.atomic",interrupted):
            try:s.run()
            except PermissionError:pass
            else:raise AssertionError("No simulated failure")
        assert s.private()==protected and s.basefiles()==accepted and not s.journal.exists()
        print('Write failure restored both files')
        def concurrent(*_):
            story.write_bytes(story.read_bytes()+b"// concurrent change\n")
            return "simulated validation"
        s.validate=concurrent
        try:s.run()
        except RuntimeError as e:assert "changed during validation" in str(e)
        else:raise AssertionError("Concurrent change ignored")
        assert b"concurrent change" in story.read_bytes() and local.read_bytes()==protected[local.name]
        print("Concurrent edit retained")

if __name__=="__main__":tests()
