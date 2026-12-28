import unittest
import forge_recovery as r

class Recovery(unittest.TestCase):
    def setUp(self):
        self.s=dict(username="Example07",playing=True,server="",script_running=False,
                    loaded_script="",script_paused=False)
    def decide(self, **changes):
        return r.decide(dict(self.s,**changes),["[Relogin] Connected successfully to Gravelyn. World loaded."],"Example07",False)
    def test_identity(self):
        self.assertEqual(self.decide(username="Example15"),"hold")
        self.assertEqual(self.decide(loaded_script="Other.cs"),"hold")
        self.assertEqual(self.decide(script_paused=True),"hold")
    def test_server(self):
        self.assertEqual(self.decide(),"start")
        self.assertEqual(self.decide(server="Twilly"),"relogin")
        self.assertEqual(self.decide(playing=False),"relogin")
        self.assertEqual(r.decide(self.s,[],"Example07",False),"relogin")
        self.assertEqual(self.decide(script_running=True,loaded_script="ForgeArmyNacht.cs"),"running")
        self.assertEqual(r.decide(self.s,[],"Example07",True),"done")
    def test_bounds(self):
        self.assertTrue(r.permitted([],100))
        self.assertFalse(r.permitted([50],100))
        self.assertFalse(r.permitted([0,300,600],900))
        self.assertTrue(r.permitted([0,300,600],3901))
    def test_no_duplicate(self):
        self.assertFalse(r.can_launch("Example15",[{"username":"Example15"}]))
        self.assertFalse(r.can_launch("Example15",[{"username":"Skua 1"}]))
        self.assertTrue(r.can_launch("Example15",[{"username":"Example03"}]))
class CrashPolicy(unittest.TestCase):
    def setUp(self):
        self.child=(123,1000)
        self.host=(100,800)
        self.exits={self.child:2020,self.host:2000}
    def reason(self,*events):
        return r.crash_reason(self.child,self.host,self.exits,set(events))
    def test_close_and_force_kill_without_error_never_launch(self):
        self.assertIsNone(self.reason())
    def test_child_and_shared_host_crashes(self):
        self.assertEqual(self.reason(self.child),"client")
        self.assertEqual(self.reason(self.host),"host")
    def test_closed_tab_before_host_crash(self):
        self.exits[self.child]=1999
        self.assertIsNone(self.reason(self.host))
    def test_pid_reuse_and_disappearing_live_tabs(self):
        self.assertIsNone(self.reason((123,999),(100,799)))
        self.exits[self.child]=0
        self.assertIsNone(self.reason(self.child,self.host))
    def test_no_host_link(self):
        self.assertIsNone(r.crash_reason(self.child,None,self.exits,{self.host}))
    def test_real_event_format(self):
        data=dict(AppName="Nachtua.exe",ProcessId="0xfb80",ProcessCreationTime="0x1dd89e989f0abe9",AppPath=str(r.CLIENT))
        self.assertEqual(r.crash_key(data),(64384,0x1dd89e989f0abe9))
        self.assertIsNone(r.crash_key(dict(data,AppPath="D:/another/Nachtua.exe")))
        self.assertIsNone(r.crash_key(dict(data,ProcessCreationTime="")))
    def test_manual_stops_and_initial_idle_tabs(self):
        s=dict(username="Example15",playing=True,server="Gravelyn",script_running=False,script_paused=False,loaded_script=r.SCRIPT)
        self.assertEqual(r.observe(s,"Example15",False),"hold")
        self.assertEqual(r.observe(dict(s,loaded_script=""),"Example15",False),"hold")
        self.assertEqual(r.observe(dict(s,playing=False),"Example15",False),"hold")
        self.assertEqual(r.observe(dict(s,script_running=True),"Example15",False),"watch")
        self.assertEqual(r.observe(dict(s,script_running=True,script_paused=True),"Example15",False),"hold")
        self.assertEqual(r.observe(dict(s,loaded_script=""),"Example15",True),"restore")
        self.assertEqual(r.observe(s,"Example15",True),"hold")

class SupervisorTests(unittest.TestCase):
    def setUp(self):
        from unittest.mock import patch
        self.tabs=[]
        self.posts=[]
        self.events=set()
        self.dead={}
        self.stop=False
        self.playing=True
        self.paused=False
        self.loaded=r.SCRIPT
        self.births={10:1000,20:1100,30:1200,40:1300}
        class Proc:
            def __init__(proc,pid):proc.key=(pid,self.births[pid])
            def times(proc):return proc.key[1],self.dead.get(proc.key[0],0)
            def close(proc):pass
        for name,func in [("Process",Proc),("api",self.endpoint),("parents",lambda:{20:10,30:10}),
                          ("crash_events",lambda:self.events),("emit",lambda *_:None)]:
            patcher=patch.object(r,name,func)
            patcher.start()
            self.addCleanup(patcher.stop)
        for patcher in [patch.object(r.time,"sleep",lambda *_:None),
                        patch.object(r.time,"time_ns",lambda: (1150-116444736000000000)*100)]:
            patcher.start()
            self.addCleanup(patcher.stop)
        self.watch=r.Supervisor(lambda:self.stop)
        self.addCleanup(self.watch.close)

    def endpoint(self,path,body=None):
        if body is not None:
            self.posts.append((path,body))
            return {"success":True}
        if path=="fleet/status":return {"tabs":self.tabs}
        if path=="accounts/saved":return {"accounts":[{"username":"Example15"},{"username":"Example03"}]}
        if path.startswith("status?tab="):
            tab=next(t for t in self.tabs if str(t["pid"])==path.split("=")[1])
            return dict(tab,loaded_script=self.loaded,script_paused=self.paused,playing=self.playing,server="Gravelyn")
        raise ValueError(path)

    def tick(self,now,*clients):
        self.tabs=[dict(pid=pid,username=name,script_running=bool(self.loaded),script_name=self.loaded)
                   for pid,name in clients]
        self.watch.tick(now)
    def test_manual_close_idle_start_and_unconfirmed_exit(self):
        self.tick(0)
        self.tick(1,(20,"Example15"))
        self.dead[20]=1500
        self.tick(5)
        self.tick(70)
        self.tick(300)
        self.assertEqual(self.posts,[])
    def test_host_crash_only_restores_remaining_tab(self):
        self.tick(0,(20,"Example15"),(30,"Example03"))
        self.dead.update({20:1400,10:1500,30:1510})
        self.events.add((10,1000))
        self.tick(10)
        self.tick(20)
        self.assertEqual(self.posts,[("accounts/launch",{"username":"Example03","server":"Gravelyn"})])
    def test_late_fault_record_and_single_restore(self):
        self.tick(0,(20,"Example15"))
        self.dead[20]=1350
        self.tick(10)
        self.assertFalse(self.posts)
        self.events.add((20,1100))
        self.tick(20)
        self.loaded=""
        self.tick(30,(40,"Example15"))
        self.tick(40,(40,"Example15"))
        self.tick(50,(40,"Example15"))
        self.tick(60)
        self.tick(600)
        self.assertEqual([p for p,_ in self.posts],["accounts/launch","scripts/start?tab=40"])
    def test_manual_close_during_restore(self):
        self.tick(0,(20,"Example15"))
        self.dead[20]=1350
        self.events.add((20,1100))
        self.tick(10)
        self.loaded=""
        self.tick(20,(40,"Example15"))
        self.tick(30)
        self.tick(40,(40,"Example15"))
        self.tick(50,(40,"Example15"))
        self.assertEqual([p for p,_ in self.posts],["accounts/launch"])
    def test_stopped_script_does_not_rearm(self):
        self.tick(0,(20,"Example15"))
        self.loaded=""
        self.tick(10,(20,"Example15"))
        self.dead[20]=1400
        self.events.add((20,1100))
        self.tick(20)
        self.assertEqual(self.posts,[])
    def test_stop_flag_wins(self):
        self.tick(0,(20,"Example15"))
        self.dead[20]=1500
        self.events.add((20,1100))
        self.stop=True
        self.tick(10)
        self.assertEqual(self.posts,[])

if __name__=="__main__":unittest.main()
