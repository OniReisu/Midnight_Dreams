import unittest,tempfile,zipfile,json,shutil
from pathlib import Path
from unittest.mock import patch
import safe_update as su
from sync import digest,Review

class SafeTests(unittest.TestCase):
    def setUp(self):
        temp=tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.home=Path(temp.name)
        self.root=self.home/'Scripts'
        self.root.mkdir()
        self.f=self.root/'Stock.cs'
        self.f.write_bytes(b'base\n')
        self.private=self.root/'My file.cs'
        self.private.write_bytes(b'mine')
        self.idx={'Stock.cs':b'base\n'}
        self.git=shutil.which('git')
    def test_merge(self):
        self.assertEqual(su.combine('Stock.cs',self.idx,b'base\n',b'new',self.git,self.home),b'new')
        with self.assertRaises(Review):su.combine('Stock.cs',{},b'mine',b'new',self.git,self.home)
        with self.assertRaises(Review):su.combine('Stock.cs',self.idx,b'mine',b'new',self.git,self.home)
        with self.assertRaises(Review):su.combine('Army/ForgeArmyNacht.cs',{},b'mine',b'new',self.git,self.home)
        self.assertEqual(su.combine('Stock.cs',{'Stock.cs':b'1\n2\n3\n'},b'a\n2\n3\n',b'1\n2\nb\n',self.git,self.home),b'a\n2\nb\n')
    def test_paths(self):
        for p in ['../escape.cs','a/../bad.cs','C:/bad.cs','NUL.cs','foo:bar.cs','/bad.cs','bad.exe']:
            with self.assertRaises(Review):su.checked(p)
    def test_simulated_failures(self):
        before=su.snapshot(self.root)
        extra=self.home/'accepted.zip'
        extra.write_bytes(b'previous')
        after={'Stock.cs':b'new','New.cs':b'test'}
        for stage in ('pre','post','write'):
            def verify():
                if stage=='post' or (stage=='pre' and self.f.read_bytes()==b'base\n'):raise Review('validation')
            original=su.atomic
            def write(p,b):
                if stage=='write' and p.name=='New.cs' and b==b'test':raise OSError('simulated')
                original(p,b)
            with patch('safe_update.atomic',write),self.assertRaises((Review,OSError)):
                su.publish(self.home,self.root,before,after,{'accepted.zip':b'next'},verify if stage=='pre' else lambda:None,verify)
            self.assertEqual(su.snapshot(self.root),before)
            self.assertEqual(extra.read_bytes(),b'previous')
        saved=su.publish(self.home,self.root,before,after,{},lambda:None,lambda:None)
        self.assertEqual(zipfile.ZipFile(saved).read('Scripts/Stock.cs'),b'base\n')
        self.assertEqual(self.private.read_bytes(),b'mine')
        self.assertEqual(self.f.read_bytes(),b'new')
        with self.assertRaises(Review):su.publish(self.home,self.root,before,after,{},lambda:None,lambda:None)
    def test_guard(self):
        with self.assertRaises(Review):su.protect(b'// Nacht patch: clear the AFK flag',b'unknown')

    
class PrivateClosureTests(unittest.TestCase):
    def test_only_known_shared_files_are_allowed(self):
        from sync import check_tree, SHARED
        for name in SHARED:
            entry = {"NachtuaCore/test.cs": ("//cs_include Scripts/"+name).encode()}
            with self.assertRaises(Review):
                check_tree(entry)
            check_tree({**entry, name:b""})
        for name in ("CoreBots.cs", "CoreStory.cs", "NachtuaCore/../CoreBots.cs", "Other.cs"):
            with self.assertRaises(Review):
                check_tree({"NachtuaCore/test.cs": ("//cs_include Scripts/"+name).encode(), name:b""})

class InstallationTests(unittest.TestCase):
    def test_migration(self):
        from sync import installed_assemblies
        with tempfile.TemporaryDirectory() as tmp, patch("sync.os.environ", {"LOCALAPPDATA": tmp}):
            for package in ["VibeSkua","Nachtua"]:
                root=Path(tmp)/package/"current"
                (root/"Assemblies").mkdir(parents=True)
                (root/"Nachtua.Manager.exe").touch()
                with self.assertRaises(Review):installed_assemblies()
                (root/"Assemblies/Skua.Core.dll").touch()
                self.assertEqual(installed_assemblies(),root/"Assemblies")

if __name__=="__main__":unittest.main()

