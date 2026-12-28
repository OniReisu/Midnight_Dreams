using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System.Reflection;

static class ArmyChecks
{
    public static void Run(string root)
    {
        var path=Path.Combine(root,"NachtsUltras-ClassData/working/Army");
        var code=File.ReadAllText(Path.Combine(path,"ArmyCoordinator.cs"));
        var forge=File.ReadAllText(Path.Combine(path,"ForgeArmyNacht.cs"));
        code+="\n"+forge[forge.IndexOf("public static class ForgeArmyPolicy",StringComparison.Ordinal)..];
        var assist=File.ReadAllText(Path.Combine(path,"ArmyAssist.cs"));
        var session=File.ReadAllText(Path.Combine(path,"../Nachtborn/NachtbornSession.cs"));
        if(!assist.Contains("FarmRoom=room;") || !session.Contains("FarmForHollowborn(j.Team,army.Room,") ||
           assist.Contains("1000+farmIndex") || session.Contains("j.Number%") || !assist.Contains("room!=Room"))
            throw new Exception("Room drift in Nachtborn");
        var core=File.ReadAllText(Path.Combine(path,"../NachtuaCore/NachtuaCore.cs"));
        code+="\n"+core[core.IndexOf("public sealed class NachtTowerException",StringComparison.Ordinal)..];
        var story=File.ReadAllText(Path.Combine(path,"../NachtuaCore/NachtuaStory.cs"));
        if(core.Split("HuntObserver?.Invoke(").Length!=11 || story.Split("HuntObserver?.Invoke(").Length!=3 ||
            !assist.Contains("if(Queue.FixedTeam)CoreBots.HuntObserver=ObserveHunt;") ||
            !assist.Contains("CoreBots.HuntObserver=null;") || !assist.Contains("Queue.Heartbeat(target,location,RoomMap())") ||
            session.IndexOf("new VoidRefuge()")<0 || session.IndexOf("new VoidChasm()")<session.IndexOf("new VoidRefuge()") ||
            session.IndexOf("army.Unlock(")<session.IndexOf("new VoidChasm()"))
            throw new Exception("Hunt coverage or Tundra gate regression");
        var handler=assist[assist.IndexOf("    private readonly ArmyHuntWatch watch=")..assist.IndexOf("    public ArmyAssist(")]
            .Replace("Environment.TickCount64","Clock");
        var tower=core[core.IndexOf("    public void TowerProgress(int through)",StringComparison.Ordinal)..core.IndexOf("    public void TravelTower(",StringComparison.Ordinal)]
            .Replace("Environment.TickCount64","Clock");
        var helmStart=forge.IndexOf("    private long nextHelm",StringComparison.Ordinal);
        if(helmStart<0)throw new Exception("Missing Forge helm recovery");
        var helm=forge[helmStart..forge.IndexOf("    private void Cleanup(",helmStart,StringComparison.Ordinal)]
            .Replace("Environment.TickCount64","Clock");
        string exercise="""
        public sealed class OfflineHelm
        {
            private enum ItemCategory {Helm,Cape}
            private record InventoryItem(int ID,string Name,bool Equipped=false,bool Upgrade=false,
                int Level=1,int EnhancementLevel=1,bool Temp=false,ItemCategory Category=ItemCategory.Helm);
            private sealed class Store
            {
                public List<InventoryItem> Items=new();
                public int FreeSlots=5;
                public bool Contains(int id)=>Items.Any(x=>x.ID==id);
                public int Attempts;
                public bool Fail;
                public Store? Destination;
                public bool ToInventory(int id)
                {
                    Attempts++;
                    if(!Fail)Destination!.Items.Add(Items.Single(i=>i.ID==id));
                    return false; // The live client reported failure even after delivery.
                }
                public void EquipItem(int id)
                {
                    Attempts++;
                    if(!Fail)Items[Items.FindIndex(x=>x.ID==id)]=Items.Single(x=>x.ID==id) with {Equipped=true};
                }
            }
            private OfflineHelm Bot=>this;
            private OfflineHelm Player=>this;
            private OfflineHelm Wait=>this;
            private Store Inventory=new(),Bank=new();
            private bool IsMember=>false;
            private bool InCombat;
            private bool Alive=>true;
            private int Level=>100;
            private long Clock=1000;
            private HashSet<int> keepIds=new();
            private void Check(){}
            private void Log(string message){}
            private bool ForTrue(Func<bool> ready,int seconds)=>ready();
            /* production helm recovery */
            public void Run()
            {
                Bank.Destination=Inventory;
                Bank.Items.AddRange([new(1,"Member",Upgrade:true),new(2,"Cape",Category:ItemCategory.Cape),
                    new(3,"Above level",EnhancementLevel:101),new(4,"Temp",Temp:true),new(5,"Fallback"),
                    new(6,"Hollowborn Void Helm")]);
                Inventory.Items.Add(new(7,"Current",Equipped:true));
                EnsureHelm();
                if(Bank.Attempts+Inventory.Attempts!=0)throw new Exception("Existing helm replaced");
                Inventory.Items.Clear();
                InCombat=true;EnsureHelm();InCombat=false;
                Inventory.FreeSlots=0;EnsureHelm();
                if(Bank.Attempts!=0)throw new Exception("Unsafe withdrawal");
                Inventory.Items.Add(new(8,"In bag"));Clock+=61000;EnsureHelm();
                if(!Inventory.Items.Single().Equipped || Bank.Attempts!=0)throw new Exception("Bag helm skipped");
                Inventory.Items.Clear();Inventory.FreeSlots=1;Clock+=61000;EnsureHelm();
                if(!Inventory.Items.Single(i=>i.ID==6).Equipped || !keepIds.Contains(6))
                    throw new Exception("Bank delivery not verified or protected");
                Inventory.Items.Clear();Bank.Items.RemoveAll(i=>i.ID>=5);Clock+=61000;EnsureHelm();
                if(Bank.Attempts!=1)throw new Exception("Ineligible helm selected");
                Bank.Items.Add(new(9,"Other helm"));Bank.Fail=true;Clock+=61000;EnsureHelm();EnsureHelm();
                if(Bank.Attempts!=2 || Inventory.Attempts!=2)throw new Exception("Unbounded or unverified withdrawal");
                Bank.Fail=false;Inventory.Fail=true;Clock+=61000;EnsureHelm();EnsureHelm();
                if(Inventory.Attempts!=3 || Inventory.Items.Single().Equipped)throw new Exception("Equip retry loop");
                Inventory.Fail=false;Clock+=61000;EnsureHelm();
                if(!Inventory.Items.Single().Equipped || Bank.Attempts!=3)throw new Exception("Bag retry failed");
                Console.WriteLine("Forge helm recovery passed.");
            }
        }
        public sealed class OfflineTower
        {
            private OfflineTower Bot=>this;
            private OfflineTower Quests=>this;
            private OfflineTower TempInv=>this;
            private OfflineTower Watchdog=>this;
            private OfflineTower Player=>this;
            private OfflineTower Monsters=>this;
            private OfflineTower Skills=>this;
            private OfflineTower Combat=>this;
            private enum ClassType {Solo}
            private sealed record Mob(string Name,int MapID,int HP,string Cell);
            private sealed record Drop(int ID,int Quantity,bool Temp);
            private sealed record Data(Drop[] Requirements);
            private Data EnsureLoad(int id)=>new(new[]{new Drop(88,1,true)});
            private Mob? Target;
            private Mob[] MapMonsters=>new[]{new Mob("Dread Terror",floorLoads,241610,"r10")};
            private string Cell="Enter";
            private Mob? CurrentClass=>null;
            private bool TimerRunning,ShouldExit,active,done;
            private bool Alive=>true;
            private bool HasTarget=>Target!=null;
            private int floorLoads,accepted,attacks;
            private long Clock,creditAt=long.MaxValue,completeAt=long.MaxValue;
            private bool isCompletedBefore(int quest,bool log)=>quest<3480;
            private bool CanComplete(int id)=>false;
            private bool Contains(string name)=>false;
            private int GetQuantity(int id)=>id==88 && Clock>=creditAt?1:0;
            private bool IsInProgress(int id)=>active;
            private void EnsureAccept(int id){if(++accepted==2 && id==3480)active=true;}
            private void EnsureComplete(int id){if(active && GetQuantity(88)==1)completeAt=Clock+1000;}
            private bool HasBeenCompleted(int id)=>done=Clock>=completeAt;
            private void EquipClass(ClassType type){}
            private bool AtTower(int f)=>true;
            private void EnterTower(int f,bool reload=false){floorLoads++;Cell="Enter";}
            private void ReachTowerCell(int f,string dest,string pad){Cell=dest;Clock+=180000;}
            private void Heartbeat(){}
            private void Logger(string message){}
            private void StartAdvanced(string cl,bool b)=>TimerRunning=true;
            private void Stop()=>TimerRunning=false;
            private void Resume(){}
            private void Sleep(int delay)=>Clock+=delay;
            private void CancelTarget()=>Target=null;
            private void Attack(int id)
            {
                if(!active || id!=floorLoads || Cell!="r10")throw new Exception("Stale attack");
                attacks++;Target=MapMonsters.Single();
                if(floorLoads==2)creditAt=Clock+1500;
            }
            private bool TowerWait(Func<bool> f,int ms){if(!f())Clock+=ms;return f();}
        """+tower+"""
            public void Run()
            {
                TowerProgress(6);
                if(!done || attacks!=3 || floorLoads!=2 || accepted!=2)
                    throw new Exception("Tower retry, stale target, temp ID or delayed turn-in failed");
                var cancelled=new OfflineTower{ShouldExit=true};
                try{cancelled.TowerProgress(6);throw new Exception("Tower ignored stop");}
                catch(OperationCanceledException){}
                Console.WriteLine("Dread Terror simulation passed. Acceptance retry, floor reload, new ID, delayed credit, turn-in, stop.");
            }
        }
        // Drive the actual script-thread handler against an in-memory client and clock.
        public sealed class OfflineHunt
        {
            private OfflineHunt Bot=>this;
            private OfflineHunt Map=>this;
            private OfflineHunt Player=>this;
            private OfflineHunt Monsters=>this;
            private OfflineHunt Inventory=>this;
            private OfflineHunt TempInv=>this;
            private OfflineHunt Watchdog=>this;
            private OfflineHunt Stats=>this;
            private OfflineHunt Skills=>this;
            private OfflineHunt Combat=>this;
            private OfflineHunt? CurrentClass=>null;
            private OfflineHunt Queue=>this;
            private OfflineHunt Snapshot()=>this;
            private bool Needed(OfflineHunt other)=>true;
            private bool TryUnlock()=>true;
            private void Checkpoint(bool ready){yields++;}
            private string me="Example14",server="offline",Username="Example14",ServerIP="offline";
            private int Room=8008,RoomNumber=8008,Kills,QuestsCompleted,MapID=2,HP=500;
            private string Name="voidchasm",Cell="r1";
            private OfflineHunt[] MapMonsters=>new[]{new OfflineHunt{Name="Void Fang"}};
            private OfflineHunt? Target=>null;
            private bool HasTarget,disposed,escorting,ShouldExit,TimerRunning;
            private bool Alive=true,LoggedIn=true,priorityCarrier=true,farming=true;
            private long Clock;
            private int yields;
            private List<string> actions=new();
            private void CancelTarget(){}
            private void StartAdvanced(string name,bool option){TimerRunning=true;}
            private void Check(){}
            private int GetQuantity(object n)=>0;
            private void Heartbeat(){}
            private void Log(string text){}
            private void Sleep(int ms){}
            private void Attack(int id)=>actions.Add("attack "+id);
            private void Jump(string cell,string pad)=>actions.Add("jump "+cell);
            private void Join(string map,string cell,string pad,bool ignoreCheck)=>actions.Add("join "+map);
        """+handler+"""
            public void Run()
            {
                void Tick(bool temp=true,bool allow=true)=>ObserveHunt("voidchasm","Void Fang",0,"Snake Ears",0,temp,"r1","Left",allow);
                void Advance(int ms){for(int t=0;t<ms;t+=1500){Tick();Clock+=1500;}}
                BossReady=true;
                Alive=false;Advance(240000);Alive=true;
                RoomNumber=1234;Advance(240000);RoomNumber=8008;
                farming=false;Advance(240000);farming=true;
                if(actions.Count!=0)throw new Exception("Rescued outside a private active farm");
                Advance(225000);
                if(yields!=0 || !actions.SequenceEqual(new[]{"attack 2","jump r1","attack 2","join voidchasm-8008"}))
                    throw new Exception("Unexpected actions "+string.Join(", ",actions));
                try{Tick();throw new Exception("Unbounded farm");}
                catch(InvalidOperationException e) when(e.Message.Contains("Snake Ears")){}
                Clock+=1500;Kills++;Tick(false,false);
                if(yields!=0)throw new Exception("Interrupted a batch");
                Clock+=1500;Tick(false);
                if(yields!=1)throw new Exception("Carrier missed pending wave");
                Console.WriteLine("Private hunt handler passed for Example14, Void Fang, Snake Ears, recovery and yield guards.");
            }
        }

        public static class ArmyExercise
        {
            static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
            public static void Run(string dir)
            {
                new OfflineHelm().Run();
                var zone=new ForgeZoneWatch();
                Check(!zone.Ejected("doomvaultb",1000) && !zone.Ejected("doomvaultb",10000) &&
                    zone.Ejected("doomvaultb",20000),"Repeated ejection must release the seat");
                Check(zone.Blocked("doomvaultb",21000) && !zone.Blocked("icewing",21000) &&
                    !zone.Blocked("doomvaultb",330000),"Zone lock should be temporary and map specific");
                Check(!zone.Ejected("doomvault",340000) && !zone.Ejected("doomvault",450000) &&
                    !zone.Ejected("doomvault",460000),"Isolated transfers counted as a lock");
                Check(!ForgeZoneWatch.Available("Zone cooldown: doomvaultb","doomvaultb") &&
                    ForgeZoneWatch.Available("Zone cooldown: doomvaultb","icewing"),"Locked helper claimed a seat");
                new OfflineHunt().Run();
                new OfflineTower().Run();
                // Recreate the Windows reader which allows read/write but blocks replacement.
                var ioDir=Path.Combine(dir,"locks");
                var owner=new ArmyCoordinator(ioDir,"Example01",true);
                owner.Set("NEEDS_HELP","Zubami");
                var boardPath=Path.Combine(ioDir,"progress.json");
                var original=owner.Snapshot().People.Single().Ticket;
                if(OperatingSystem.IsWindows())
                {
                    using var reader=File.Open(boardPath,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
                    var release=new System.Threading.Thread(()=>{System.Threading.Thread.Sleep(250);reader.Dispose();});
                    release.Start();
                    try{owner.Heartbeat();}finally{release.Join();}
                    var stillWaiting=owner.Snapshot().People.Single();
                    Check(stillWaiting.Ticket==original && stillWaiting.State=="NEEDS_HELP" && stillWaiting.Task=="Zubami","Lost request after transient lock");
                    Console.WriteLine("Windows queue replacement survived a 250ms reader lock and kept Example01 queued.");
                }
                var pulse=new ArmyHeartbeat();
                Action transient=()=>throw new ArmySessionException("temporary",null,true);
                pulse.Send(transient,0);
                pulse.Send(()=>owner.Heartbeat(),5000);
                pulse.Send(transient,16000);
                bool permanent=false;
                try{pulse.Send(transient,31000);}catch(ArmySessionException){permanent=true;}
                Check(permanent,"Lost persistent heartbeat fault");
                bool revoked=false;
                try{new ArmyHeartbeat().Send(()=>throw new ArmySessionException("replaced"),0);}
                catch(ArmySessionException){revoked=true;}
                Check(revoked,"Swallowed session replacement");
                if(OperatingSystem.IsWindows())
                {
                    string file=Path.Combine(ioDir,"Example01.json");
                    ArmyFiles.Publish(file,"last good");
                    bool reported=false;
                    using(var reader=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
                    {
                        try{ArmyFiles.Publish(file,"locked");}
                        catch(ArmySessionException ex){reported=ex.Transient && ex.Message.Contains(file) && ex.Message.Contains("replace");}
                        Check(reported && ArmyFiles.Read(file)=="last good","Lost previous report or file diagnostics");
                    }
                    Check(Directory.GetFiles(ioDir,"*.tmp").Length==0,"Abandoned temporary files");
                    using(var reader=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                    {
                        // On Windows, even a delete-sharing handle can block MoveFileEx
                        // until the actual reader closes it.
                        var closeReader=new System.Threading.Thread(()=>{System.Threading.Thread.Sleep(250);reader.Dispose();});
                        closeReader.Start();
                        try{ArmyFiles.Publish(file,"recovered");}finally{closeReader.Join();}
                        Check(ArmyFiles.Read(file)=="recovered","Unable to publish after recovery");
                    }
                    var waiting=new ArmyHeartbeat();
                    using(var reader=File.Open(boardPath,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
                        waiting.Send(()=>owner.Heartbeat(""),0);
                    waiting.Send(()=>owner.Heartbeat(""),2000);
                    Check(owner.Snapshot().People.Single().Ticket==original,"Long lock lost membership");
                    var reports=new ArmyReportWriter();
                    string? warning=null;
                    using(var reader=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
                        reports.Save(file,"blocked",s=>warning=s,0);
                    Check(warning!=null && warning.Contains(file) && reports.Delayed && ArmyFiles.Read(file)=="recovered","Report lock stopped the master");
                    reports.Save(file,"newest",s=>warning=s,31000);
                    Check(!reports.Delayed && ArmyFiles.Read(file)=="newest","Report failed to recover");
                }
                Console.WriteLine("Heartbeat recovery, expiry, session replacement, atomic report recovery and cleanup passed.");
                var names=Enumerable.Range(0,16).Select(i=>i==4?"Example05":"P"+i).ToArray();
                var watch=new ArmyHuntWatch();
                ArmyHuntWatch.Action Step(long now,int kills=0,int quests=0,int items=0,int mob=0,int hp=0,string key="fang")
                    =>watch.Observe(now,key,kills,quests,items,mob,hp);
                Check(Step(0)==ArmyHuntWatch.Action.None && Step(74000)==ArmyHuntWatch.Action.None,"Early rescue");
                Check(Step(75000)==ArmyHuntWatch.Action.Target && Step(76000)==ArmyHuntWatch.Action.None,"Target cooldown");
                Check(Step(120000)==ArmyHuntWatch.Action.Jump,"Cell rescue");
                Check(Step(165000)==ArmyHuntWatch.Action.Rejoin,"Room rescue");
                Check(Step(225000)==ArmyHuntWatch.Action.Stop,"Unbounded recovery");
                watch.Reset();
                Step(0); Step(74000,1); Step(142000,1,1); Step(210000,1,1,1);
                Check(Step(238000,1,1,1,7,800)==ArmyHuntWatch.Action.None && Step(278000,1,1,1,7,600)==ArmyHuntWatch.Action.None &&
                    Step(309000,1,1,1,7,600)==ArmyHuntWatch.Action.None,"Mistook active hunt for a stall");
                Check(Step(353000,1,1,1,7,600)==ArmyHuntWatch.Action.Target,"Frozen target was progress");
                Check(Step(403000,key:"new")==ArmyHuntWatch.Action.None,"New item inherited previous recovery");
                Console.WriteLine("Farm rescue passed: idle, jump, rejoin, bound, progress signals and target HP.");
                var fixedNames=new[]{"Example01","Example02","Example03","Example04","Example05"}.Concat(names.Skip(5)).ToArray();
                {
                    var roster=fixedNames.Take(4).Concat(new[]{"Example16","Example09","Example12","Example15"}).Concat(names.Skip(8)).ToArray();
                    var clients=roster.Select(n=>new ArmyCoordinator(Path.Combine(dir,"forge"),n,false,false,ForgeArmyPolicy.Regulars)).ToArray();
                    var maps=new[]{"towerofdoom10","doomvaultb","gravestrike","charredplains"};
                    for(int i=0;i<clients.Length;i++)
                    {
                        clients[i].Set(i<4?"READY":"FARMING","Valiance");
                        clients[i].ReportTurnIns(0);
                        if(i>=4 && i<8)clients[i].Heartbeat(maps[i-4]+"|8008|r1|Left|8|4");
                        if(i>=8)clients[i].Heartbeat("towerofdoom10|9008|r1|Left|8|6");
                    }
                    var leases=clients.Take(4).Select(q=>new ArmyCoordinator.QuestEscort(q)).ToArray();
                    var delay=new Dictionary<string,long>();
                    ArmyCoordinator.Member? Pick(int i)=>ForgeArmyPolicy.Assign(leases[i],clients[i].Snapshot(),roster[i],8008,ArmyCoordinator.Now,delay);
                    foreach(int i in new[]{3,0,2,1})Check(Pick(i)?.Name==roster[i+4],"Wrong Forge pair "+i);
                    clients[4].Heartbeat("");
                    Check(Pick(0)==null && leases[0].Assigned,"Lost farmer between kills");
                    clients[4].Heartbeat("necrodungeon|8008|r5|Left|8|0");
                    Check(Pick(0)?.Name=="Example16","Did not follow to next fight");
                    clients[4].ReportTurnIns(1);
                    Check(Pick(0)==null && !leases[0].Assigned,"Turn-in retained a seat");
                    Check(Pick(0)!=null && leases[0].Seat>0,"No extra seat for released helper");
                    leases[0].Dispose();
                    clients[7].Heartbeat("charredplains|8008|r1|Left|2|6");
                    leases[3].Dispose();
                    clients[3].Set("COMPLETE","Left");
                    Check(Pick(0)?.Name=="Example15","No fallback when preferred helper left");
                    foreach(var lease in leases)lease.Dispose();
                    // A seven-person room admits six helpers. A second farmer already on
                    // that map consumes one of those places, even before getting a target.
                    var crowd=roster.Take(9).Select(n=>new ArmyCoordinator(Path.Combine(dir,"fill"),n,false,false,ForgeArmyPolicy.Regulars)).ToArray();
                    for(int i=0;i<9;i++)crowd[i].Set(i<7?"READY":"FARMING","Elysium");
                    var forgeSeats=crowd.Take(7).Select(q=>new ArmyCoordinator.QuestEscort(q)).ToArray();
                    ArmyCoordinator.Member? Claim(int i)=>ForgeArmyPolicy.Assign(forgeSeats[i],crowd[i].Snapshot(),roster[i],8008,ArmyCoordinator.Now,delay);
                    crowd[7].ReportTurnIns(0);
                    crowd[7].Heartbeat("frozenlair|8008|r3|Left|4|2","frozenlair","frozenlair");
                    for(int i=0;i<6;i++)
                    {
                        Check(Claim(i)?.Name==roster[7] && forgeSeats[i].Seat==i,"Shared quest seat "+i);
                        crowd[i].Set("ESCORT","Helping "+roster[7]+" with Elysium as Void Highlord");
                    }
                    Check(Claim(6)==null,"Seven-player room overflow");
                    forgeSeats[1].Dispose();crowd[1].Set("READY","Free");
                    crowd[8].Heartbeat("","frozenlair","frozenlair");
                    Check(Claim(6)==null,"Co-located farmer ignored");
                    crowd[8].Heartbeat("","battleon","battleon");
                    Check(Claim(6)?.Name==roster[7] && forgeSeats[6].Seat==1,"Could not reuse released seat");
                    crowd[7].Heartbeat("dragonchallenge|8008|r1|Left|3|1","dragonchallenge","dragonchallenge");
                    Check(Claim(5)==null && !forgeSeats[5].Assigned && Claim(0)!=null,"Smaller room did not release surplus");
                    crowd[7].ReportTurnIns(1);
                    Check(Claim(0)==null && !forgeSeats[0].Assigned && Claim(6)==null && !forgeSeats[6].Assigned,"Extra helpers ignored turn-in");
                    foreach(var seat in forgeSeats)seat.Dispose();
                    Console.WriteLine("Forge extra seats passed. Shared target, room limits, reuse, map change and turn-in.");
                    Check(!ForgeArmyPolicy.Valid("x-1234|8008|r|Left|1|6".Split('|'),8008),"Unsafe map accepted");
                    Check(ForgeArmyPolicy.HelperClass("Example01",s=>true)=="Guardian" &&
                        ForgeArmyPolicy.HelperClass("Example01",s=>s=="Void Highlord")=="Void Highlord" &&
                        ForgeArmyPolicy.HelperClass("Example03",s=>false)=="","Class ownership fallback");
                    var forgeWatch=new ForgeArmyWatch();
                    forgeWatch.Observe(0,"boss",0,true); forgeWatch.Observe(5000,"boss",0,false);
                    forgeWatch.Observe(9000,"boss",0,true); forgeWatch.Observe(13000,"boss",0,false);
                    Check(forgeWatch.Observe(16000,"boss",0,true)==6 && forgeWatch.Observe(17000,"boss",1,true)==0 &&
                        forgeWatch.Observe(108000,"boss",1,true)==5,"Death or long fight priority");
                    Check(ForgeArmyPolicy.Gate(8742,s=>false,s=>24,true,true,true).Contains("24/25") &&
                        ForgeArmyPolicy.Gate(8742,s=>true,s=>5,true,true,true)=="" &&
                        ForgeArmyPolicy.Gate(8742,s=>true,s=>25,true,true,false).Contains("8746") &&
                        ForgeArmyPolicy.Gate(9172,s=>true,s=>10,true,true,true)=="" &&
                        ForgeArmyPolicy.Gate(9172,s=>false,s=>25,true,true,true).Contains("25/30") &&
                        ForgeArmyPolicy.Gate(9172,s=>true,s=>99,false,true,true)!="","Insignia preflight");
                    var forgeRows=new[]{"Forge Weapon","Lacerate","Smite","Praxis","Forge Helm","Vim","Examen","Anima","Pneuma",
                        "Forge Cape","Absolution","Vainglory","Avarice","Penitence","Lament","Valiance","Elysium"}
                        .ToDictionary(n=>n,n=>"Unlocked");
                    Check(ForgeArmyPolicy.UltraStatus(forgeRows).StartsWith("Ultra ready (17/17) / Forge 17/19") &&
                        ForgeArmyPolicy.UltraStatus(forgeRows).Contains("Dauntless (unknown)"),"Missing reward scans blocked entry");
                    foreach(string key in forgeRows.Keys.ToArray())
                    {
                        forgeRows[key]="In progress";
                        Check(ForgeArmyPolicy.UltraStatus(forgeRows).StartsWith("Ultra prep (16/17) - missing "+key+" / Forge 16/19"),"Required enhancement skipped "+key);
                        forgeRows[key]="Unlocked";
                    }
                    forgeRows["Arcana's Concerto"]="Deferred";
                    forgeRows["Dauntless"]="Pending";
                    forgeRows["Hearty"]="Unknown";
                    forgeRows["Ravenous"]="In progress";
                    forgeRows["Acheron"]="Locked";
                    forgeRows["Awe"]="Unknown";
                    Check(ForgeArmyPolicy.UltraStatus(forgeRows)=="Ultra ready (17/17) / Forge 17/19 / After Ultras: Arcana's Concerto, Dauntless","Reward lockout");
                    forgeRows["Arcana's Concerto"]="Unlocked";
                    Check(ForgeArmyPolicy.UltraStatus(forgeRows)=="Ultra ready (17/17) / Forge 18/19 / After Ultras: Dauntless","Reward tracking");
                    forgeRows["Dauntless"]="Unlocked";
                    Check(ForgeArmyPolicy.UltraStatus(forgeRows)=="Ultra ready (17/17) / Forge 19/19","Optional upgrades required");
                    Check(!ForgeArmyPolicy.Required(8742) && !ForgeArmyPolicy.Required(9172) && !ForgeArmyPolicy.Required(9466) &&
                          !ForgeArmyPolicy.Required(9560) && !ForgeArmyPolicy.Required(8820) && ForgeArmyPolicy.Required(8821),"Forge priority drift");
                    forgeRows.Remove("Elysium");
                    Check(ForgeArmyPolicy.UltraStatus(forgeRows).Contains("readiness unknown"),"Incomplete scan marked ready");
                    Console.WriteLine("Forge stages passed for 17 entry requirements, two Ultra rewards and excluded enhancements.");
                    var rescue=new ArmyCoordinator.Board();
                    var skills=new Dictionary<string,string[]>{
                        ["Example01"]=["Guardian","Verus DoomKnight","Lord of Order","Legion Revenant"],
                        ["Example05"]=["Time Emperor","Verus DoomKnight","Lord of Order"],
                        ["Example03"]=["Quantum Chronomancer","Verus DoomKnight","Legion Revenant"],
                        ["Example04"]=["Lord of Order","Legion Revenant","Verus DoomKnight"],
                        ["Example02"]=["Lord of Order","Legion Revenant","Verus DoomKnight"],
                        ["Example06"]=["Archivist of Temporis","Lord of Order","Verus DoomKnight"],
                        ["Example08"]=["Lord of Order","Legion Revenant","Verus DoomKnight"],
                        ["Example15"]=["Lord of Order","ArchPaladin"],["Example14"]=["ArchPaladin"]};
                    foreach(var n in skills.Keys)rescue.People.Add(new ArmyCoordinator.Member{Name=n,State="READY",Pulse=ArmyCoordinator.Now});
                    var beast=rescue.People.Single(p=>p.Name=="Example14");
                    var ice=rescue.People.Single(p=>p.Name=="Example15");
                    beast.State=ice.State="FARMING";
                    beast.Target="sevencircleswar|8008|r17|Left|9|8|Beast";
                    ice.Target="icewing|8008|r2|Left|1|8|Icewing";
                    List<ForgeArmyPolicy.Group> Plans()=>ForgeArmyPolicy.Groups(rescue,ArmyCoordinator.Now,8008,p=>skills[p.Name]);
                    var firstPlan=Plans().Single();
                    Check(firstPlan.Roles.Count==7 && firstPlan.Roles["Example01"]=="Guardian" &&
                        firstPlan.Roles["Example05"]=="Time Emperor" && firstPlan.Roles["Example03"]=="Quantum Chronomancer" &&
                        firstPlan.Roles["Example14"]=="ArchPaladin" && firstPlan.Roles.Values.Distinct().Count()==7,"Beast group");
                    beast.Target="";
                    var secondPlan=Plans().Single();
                    Check(secondPlan.Roles.Count==7 && secondPlan.Roles["Example15"]=="Lord of Order" &&
                        secondPlan.Roles["Example06"]=="Archivist of Temporis","Icewing group");
                    ice.Target="map|8008|r1|Left|1|6";
                    skills["Example02"]=["ArchPaladin"];
                    Check(Plans().Single().Roles.Count==4,"Failed to escalate a repeated wipe");
                    ice.Task="Elysium / Azalith";ice.Target="celestialpast|8008|r11a|Left|23|4";
                    skills["Example01"]=["Chrono ShadowHunter","Guardian"];
                    var az=Plans().Single();
                    Check(az.Boss=="Azalith" && az.Raid && az.Roles.Count==7 && az.Capacity==7 &&
                        az.Roles["Example01"]=="Guardian" && az.Roles["Example05"]=="Time Emperor" &&
                        az.Roles["Example03"]=="Quantum Chronomancer" && az.Roles["Example15"]=="Lord of Order" &&
                        az.Roles["Example06"]=="Archivist of Temporis" &&
                        az.Roles.Values.Distinct().Count()==7,"Azalith did not use the unique Ultra lineup");
                    beast.Task=ice.Task;beast.Changed=ice.Changed+1;
                    beast.Target="celestialpast|8008|r11a|Left|23|8|Azalith!";
                    var two=Plans().Single();
                    Check(two.Farmer==ice && two.Roles["Example14"]=="ArchPaladin" && two.Roles.Count==7 &&
                        two.Roles.Values.Distinct().Count()==7,"Second collector duplicated the group or lost credit");
                    var extraCollector=new ArmyCoordinator.Member{Name="Extra",State="FARMING",Pulse=ArmyCoordinator.Now,
                        Task=ice.Task,Target=ice.Target,Changed=beast.Changed+1};
                    skills[extraCollector.Name]=["Quantum Chronomancer","Void Highlord"];
                    rescue.People.Add(extraCollector);
                    var pair=Plans().Single();
                    Check(pair.Roles.ContainsKey(ice.Name) && pair.Roles.ContainsKey(beast.Name) &&
                        !pair.Roles.ContainsKey(extraCollector.Name) && pair.Roles.Count==7,"Azalith exceeded two or skipped first pair");
                    rescue.People.Remove(extraCollector);
                    Check(!ForgeArmyPolicy.AzPull(6) && ForgeArmyPolicy.AzPull(7),"Azalith pull size");
                    beast.Target="celestialpast|8008|r11a|Left|23|8|Azalith:ArchPaladin+";
                    Check(ForgeArmyPolicy.AzReady(beast,"ArchPaladin") && !ForgeArmyPolicy.AzReady(beast,"Lord of Order"),
                        "False positive on collector class readiness");
                    beast.Task="";beast.Target="";
                    var night=rescue.People.Single(p=>p.Name=="Example05");
                    night.State="ESCORT";night.Task="Helping Example14 with Slugbutter as Lord of Order";
                    skills["Example02"]=["ArchPaladin","Time Emperor"];
                    var without=Plans().Single();
                    Check(!without.Roles.ContainsKey(night.Name) && !without.Roles.ContainsValue("Time Emperor") &&
                        without.Roles.Values.Contains("ArchPaladin"),"Azalith stole a helper or reassigned TE");
                    night.State="READY";night.Task="";
                    var limited=Plans().Single();
                    Check(limited.Roles["Example05"]=="Time Emperor","Missing TE after return");
                    var readyHelper=rescue.People.Single(p=>p.Name=="Example06");
                    readyHelper.State="ESCORT";readyHelper.Task="Helping Example15 with Azalith as ArchPaladin [ready]";
                    skills["Example06"]=["ArchPaladin","Archivist of Temporis"];
                    ice.Target="celestialpast|8008|r11a|Left|23|8|Azalith:Lord of Order!";
                    Check(ForgeArmyPolicy.AzReady(readyHelper,"ArchPaladin") &&
                        !ForgeArmyPolicy.AzReady(readyHelper,"Archivist of Temporis") &&
                        Plans().Single().Roles["Example06"]=="ArchPaladin","Changed class during a live pull");
                    readyHelper.State="READY";readyHelper.Task="";
                    ice.Target="celestialpast|8008|r11a|Left|23|8|Azalith";
                    Check(Plans().Single().Roles["Example06"]=="Archivist of Temporis","No upgrade before next pull");
                    skills["Example06"]=["Archivist of Temporis","Lord of Order","Verus DoomKnight"];
                    var thin=new ArmyCoordinator.Board();
                    var only=new Dictionary<string,string[]>();
                    for(int i=0;i<7;i++)
                    {
                        var thinMember=new ArmyCoordinator.Member{Name="Thin"+i,State=i==0?"FARMING":"READY",
                            Pulse=ArmyCoordinator.Now,Task=i==0?ice.Task:"",Target=i==0?ice.Target:""};
                        thin.People.Add(thinMember);only[thinMember.Name]=new[]{"Void Highlord"};
                    }
                    ForgeArmyPolicy.Group Thin()=>ForgeArmyPolicy.Groups(thin,ArmyCoordinator.Now,8008,p=>only[p.Name]).Single();
                    Check(Thin().Roles.Count==1 && Thin().Roles["Thin0"]=="Void Highlord","Stacked duplicate VHL");
                    only["Thin0"]=["Void Highlord","Lord of Order"];
                    only["Thin1"]=["Void Highlord","Legion Revenant"];
                    only["Thin2"]=["Lord of Order","Verus DoomKnight"];
                    only["Thin3"]=["Guardian","Quantum Chronomancer"];
                    only["Thin4"]=["Guardian"];
                    var swapped=Thin();
                    Check(swapped.Roles.Count==6 && swapped.Roles["Thin0"]=="Lord of Order" &&
                        swapped.Roles["Thin3"]=="Quantum Chronomancer" && swapped.Roles["Thin4"]=="Guardian" &&
                        swapped.Roles.Values.Distinct().Count()==6,"Flexible classes blocked a specialist");
                    thin.People.Reverse();
                    Check(swapped.Roles.All(k=>Thin().Roles[k.Key]==k.Value),"Room order changed the plan");
                    Console.WriteLine("Azalith passed. Seven unique roles, collector sharing, busy owners, replacements and VHL deduplication.");
                    ice.Task="Elysium";ice.Target="towerofdoom10|8008|r10|Left|25|8|Slugbutter";
                    var slug=Plans().Single();
                    Check(slug.Boss=="Slugbutter" && slug.Roles["Example01"]=="Guardian" &&
                        slug.Roles.Values.Contains("Lord of Order") && slug.Roles.Values.Contains("ArchPaladin") &&
                        slug.Roles.Count<=slug.Capacity,"Slugbutter helper rotations");
                    Check(ForgeArmyPolicy.FollowStep(false,false,false,false,0)==ForgeArmyPolicy.Move.Follow &&
                          ForgeArmyPolicy.FollowStep(false,false,false,false,1)==ForgeArmyPolicy.Move.Follow &&
                          ForgeArmyPolicy.FollowStep(false,false,false,false,2)==ForgeArmyPolicy.Move.Join,
                          "Go to farmer first, then try their private map");
                    Check(ForgeArmyPolicy.FollowStep(true,false,false,true,2)==ForgeArmyPolicy.Move.ChangeRoom &&
                          ForgeArmyPolicy.FollowStep(true,true,false,true,1)==ForgeArmyPolicy.Move.Follow &&
                          ForgeArmyPolicy.FollowStep(true,true,true,false,0)==ForgeArmyPolicy.Move.Jump &&
                          ForgeArmyPolicy.FollowStep(true,true,true,false,1)==ForgeArmyPolicy.Move.Follow &&
                          ForgeArmyPolicy.FollowStep(true,true,true,true,0)==ForgeArmyPolicy.Move.Ready,
                          "Helper wrong instance, missing farmer, respawn, redirect or arrival");
                    Check(ForgeArmyPolicy.QuantumSequence().SequenceEqual(new[]{2,1,1,1,3,4,1}),"QCM helper burst order");
                    Console.WriteLine("Forge helper follow passed. Slugbutter roles, arrival, respawn, fallback and QCM sequence.");
                    ice.Target="ectocave|8008|Boss|Left|25|2";
                    Check(Plans().Single().Roles.Count==6,"Idle helpers did not fill Ektorax");
                    var busy=rescue.People.First(p=>p.State=="READY");
                    busy.State="ESCORT";busy.Task="Helping Example14 with Penitence as Guardian";
                    Check(!Plans().Single().Roles.ContainsKey(busy.Name),"Stole an active helper");
                    busy.State="READY";busy.Task="";
                    Check(ForgeArmyPolicy.ValianceBlock(false,false,11).Contains("11/13"),"Lost daily prerequisite");
                    Check(ForgeArmyPolicy.ValianceBlock(false,true,0)=="" && ForgeArmyPolicy.ValianceBlock(true,false,0)=="" &&
                        ForgeArmyPolicy.ValianceBlock(false,false,13)=="","Incorrect daily gate");
                    Check(NachtTravel.StarReady(true,true,30) && !NachtTravel.StarReady(true,true,29)
                        && !NachtTravel.StarReady(true,false,30) && !NachtTravel.StarReady(false,true,30),
                        "Quest 4413 acceptance, badge or full stack");
                    Check(ForgeArmyPolicy.FollowStep(false,false,false,false,0,"doomvaultb")==ForgeArmyPolicy.Move.Enter &&
                        ForgeArmyPolicy.FollowStep(true,true,true,false,1,"doomvaultb")==ForgeArmyPolicy.Move.Jump &&
                        ForgeArmyPolicy.FollowStep(true,true,false,false,0,"doomvaultb")==ForgeArmyPolicy.Move.Wait &&
                        ForgeArmyPolicy.FollowStep(true,true,true,true,0,"doomvaultb")==ForgeArmyPolicy.Move.Ready &&
                        ForgeArmyPolicy.FollowStep(false,false,false,false,0,"towerofdoom10")==ForgeArmyPolicy.Move.Enter &&
                        ForgeArmyPolicy.FollowStep(false,false,false,false,0,"dreadrock")==ForgeArmyPolicy.Move.Follow,
                        "Restricted map transfer or ordinary follow regressed");
                    Check(ForgeArmyPolicy.Trapped("towerofdoom3","Prison") && !ForgeArmyPolicy.Trapped("towerofdoom3","r4") &&
                        !ForgeArmyPolicy.Trapped("elsewhere","Prison"),"Helper must release even when the farmer changes cell");
                    int attempts=0,resets=0;
                    Check(!NachtTravel.Reach(()=>++attempts>3,()=>resets++),"Unbounded join");
                    Check(attempts==3 && resets==1,"Failed Citadel should get one reset and three tries");
                    attempts=0;resets=0;
                    Check(NachtTravel.Reach(()=>++attempts==2,()=>resets++) && attempts==2,"Retry did not recover");
                    var winter=new DateTimeOffset(2026,12,20,4,59,59,TimeSpan.Zero);
                    var after=winter.AddSeconds(61);
                    var daily=new ForgeDailyQueue();
                    Check(ForgeDailyQueue.Next(winter)==after,"Eastern winter reset plus grace");
                    Check(ForgeDailyQueue.Next(new DateTimeOffset(2026,7,1,3,0,0,TimeSpan.Zero))==
                        new DateTimeOffset(2026,7,1,4,1,0,TimeSpan.Zero),"Eastern summer reset");
                    Check(ForgeDailyQueue.Next(new DateTimeOffset(2026,3,8,5,10,0,TimeSpan.Zero))==
                        new DateTimeOffset(2026,3,9,4,1,0,TimeSpan.Zero),"DST transition");
                    daily.Lock(8741,3596,winter);daily.Lock(8741,2091,winter);daily.Lock(8741,3596,winter);
                    Check(daily.Pending && !daily.Due(after.AddSeconds(-1)),"Premature daily replay");
                    int checks=0;
                    Check(daily.Take(after,id=>{checks++;return true;}).Count==0 && checks==2 &&
                        !daily.Due(after.AddMinutes(4)),"Stale daily flag must back off");
                    Check(daily.Take(after.AddMinutes(5),id=>id==2091).SetEquals(new[]{8741}) &&
                        daily.Pending,"A second lock must not suppress the open daily");
                    daily.Clear(8741);
                    Check(!daily.Pending,"Unlocked objective retained");
                    daily.Lock(8821,2091,winter);daily.Lock(8741,2091,winter);
                    Check(daily.Take(after,_=>false).SetEquals(new[]{8741,8821}) && !daily.Pending &&
                        daily.Take(after,_=>false).Count==0,"Lost or duplicated daily objective");
                    var tw=new NachtTowerWatch(0);
                    Check(tw.Observe(0,241610)==0 && tw.Observe(14000,241610)==0 &&
                        tw.Observe(15000,241610)==1 && tw.Observe(30000,241610)==2,"Stuck tower target recovery");
                    Check(tw.Observe(31000,200000)==0 && tw.Observe(45000,150000)==0 &&
                        tw.Observe(59000,150000)==0 && tw.Observe(60000,150000)==1,"Progress must reset recovery");
                    var dead=new NachtTowerWatch(0);
                    Check(dead.Observe(0,0)==0 && dead.Observe(15000,0)==2,"Missing or dead boss must reacquire");
                    Console.WriteLine("Tower recovery and Forge daily reset checks passed.");
                    Check(NachtTower.NeedsExit("Prison") && !NachtTower.NeedsExit("r10"),"Prison re-entry");
                    var ledger=new ForgeMaterials();
                    ledger.Record(dir,"alpha","Void Aura",19,750,"bag",100);
                    ledger.Record(dir,"alpha","Void Aura",19,750,"bag",200);
                    ledger.Record(dir,"alpha","Void Aura",20,750,"bag",300);
                    var events=File.ReadAllLines(Path.Combine(dir,"Materials","alpha.tsv"));
                    Check(events.Length==2 && events.Last().Contains("Void Aura\t20\t750"),"Lost quantity or duplicated sample");
                    var token=new ForgeDropWatch();
                    const string paladin="overworld|Undead Paladin Token";
                    token.Observe(0,paladin,0,0);
                    for(int tick=1;tick<=30;tick++)
                        Check(token.Observe(tick*120000,paladin,0,tick*25)==ForgeDropWatch.Step.None,
                            "A healthy Artix farm was interrupted");
                    Check(token.Observe(3720000,paladin,0,750)==ForgeDropWatch.Step.Retarget,"No kill recovery for Artix");
                    Check(token.Observe(3840000,paladin,0,750)==ForgeDropWatch.Step.Rejoin,"No rejoin after Artix stall");
                    Check(token.Observe(3960000,paladin,0,751)==ForgeDropWatch.Step.None,"New kills did not clear Artix stall");
                    var azWatch=new ForgeAzWatch(0);
                    Check(!azWatch.Expired(600000,10),"Deaths by themselves ended an active kill");
                    azWatch.Observe(650000,410000000,10);
                    Check(!azWatch.Expired(730000,16),"Lost a live fight despite HP progress");
                    Check(azWatch.Expired(1380000,16),"Unbounded dead fight");
                    Check(azWatch.Expired(7200001,20),"Lost Azalith safety limit");
                    Check(ForgeKit.Change("Guardian",1,"Guardian",2) && ForgeKit.Change("Guardian",1,"Lord of Order",1) &&
                        !ForgeKit.Change("Guardian",1,"guardian",1),"Kit class or equipment change");
                    Console.WriteLine("Loadouts passed. Equipment changes, rare token progress and Azalith deaths.");
                    var rare=new ForgeDropWatch();
                    rare.Observe(0,"pride|Key of Pride",0,0);
                    rare.Observe(120000,"pride|Key of Pride",0,10);
                    rare.Observe(240000,"pride|Key of Pride",0,20);
                    Check(rare.Observe(360000,"pride|Key of Pride",0,35)==ForgeDropWatch.Step.None,"Premature rare-drop timeout");
                    Check(rare.Observe(1800000,"pride|Key of Pride",0,90)==ForgeDropWatch.Step.Defer,"Unbounded rare drop");
                    var dropTest=new ForgeDropWatch();
                    dropTest.Observe(0,"helm",0,10);
                    Check(dropTest.Observe(120000,"helm",0,21)==ForgeDropWatch.Step.Retarget &&
                        dropTest.Observe(240000,"helm",0,33)==ForgeDropWatch.Step.Rejoin &&
                        dropTest.Observe(360000,"helm",0,44)==ForgeDropWatch.Step.Defer &&
                        dropTest.Observe(490000,"helm",1,66)==ForgeDropWatch.Step.None,"Drop stall thresholds");
                    const string gemKey="shadowfallwar|Ultimate Darkness Gem";
                    dropTest.Reset();dropTest.Observe(0,gemKey,15,0);
                    Check(dropTest.Observe(120000,gemKey,15,50)==ForgeDropWatch.Step.Retarget &&
                        dropTest.Observe(240000,gemKey,15,100)==ForgeDropWatch.Step.Rejoin &&
                        dropTest.Observe(360000,gemKey,15,145)==ForgeDropWatch.Step.None &&
                        dropTest.Observe(1800000,gemKey,15,500)==ForgeDropWatch.Step.Defer &&
                        dropTest.Observe(1810000,gemKey,16,510)==ForgeDropWatch.Step.None,"Gem dry streak and timeout");
                    Check(ForgeArmyPolicy.Spare("Cape",false,false,true,0) && ForgeArmyPolicy.Spare("Pet",false,false,false,1) &&
                        !ForgeArmyPolicy.Spare("Sword",true,false,true,1) && !ForgeArmyPolicy.Spare("Armor",false,true,true,1) &&
                        !ForgeArmyPolicy.Spare("Class",false,false,true,1) && !ForgeArmyPolicy.Spare("Pet",false,false,false,0),"Bank exclusions");
                    Console.WriteLine("Forge recovery passed. Two seven-player lineups, escalation, gear protections and drop checks.");
                    for(int floor=1;floor<=10;floor++)
                        Check(NachtTower.Floor(NachtTower.Map(floor).ToUpperInvariant()+"-8008")==floor,"Tower map naming");
                    Check(NachtTower.Floor("towerofdoom11")==0 && NachtTower.Floor("towerofdoom1")==0 &&
                        NachtTower.Floor("doomvault")==0 && NachtTower.Bosses[8]=="Dread Fang" &&
                        NachtTower.Bosses[9]=="Slugbutter","Invalid Tower floor or boss");
                    Check(NachtTower.Route(new[]{"Enter","r10","r3","r1","r2","r3","Exit"},"r1","r10")
                        .SequenceEqual(new[]{"r2","r3","r10"}),"Tower room order or duplicate target");
                    Check(NachtTower.Route(new[]{"Enter","r1","r2","r3"},"r3","r1").SequenceEqual(new[]{"r1"}),"Tower backtracking");
                    Check(NachtTower.Route(new[]{"Wait","Enter","r2","r3","r10","Prison","Blank"},"Enter","r10")
                        .SequenceEqual(new[]{"r2","r3","r10"}),"Tower map two must clear Enter before r2 and never invent r1");
                    Console.WriteLine("Forge Tower routes passed for all ten maps, casing, numbered rooms, respawn and invalid floors.");
                    Console.WriteLine("Forge Army passed. 16 clients, four pairs, continuity, fallback, private rooms, death priority and gates.");
                }
                var escortGroup=fixedNames.Take(6).Select((n,i)=>new ArmyCoordinator(Path.Combine(dir,"quest-follow"),n,i<4,false,fixedNames.Take(5).ToArray())).ToArray();
                escortGroup[0].Set("READY","Help");escortGroup[1].Set("READY","Help");
                var farmer=escortGroup[5];
                farmer.Set("FARMING","Reputation");
                farmer.ReportTurnIns(20);
                farmer.Heartbeat("trygve|8008|r2|Left|3");
                using(var pin=new ArmyCoordinator.QuestEscort(escortGroup[0]))
                using(var secondPin=new ArmyCoordinator.QuestEscort(escortGroup[1]))
                {
                    Check(pin.Follow(escortGroup[0].Snapshot(),ArmyCoordinator.Now)?.Name=="P5","No initial escort");
                    Check(secondPin.Follow(escortGroup[1].Snapshot(),ArmyCoordinator.Now)==null,"Duplicate escort");
                    farmer.Heartbeat("");
                    var gap=escortGroup[0].Snapshot();
                    long later=ArmyCoordinator.Now+50000;
                    gap.People.Single(p=>p.Name=="P5").Pulse=later;
                    Check(pin.Follow(gap,later)==null && pin.Assigned,"Lost farmer between targets");
                    farmer.Heartbeat("neotower|8008|r7|Left|12");
                    Check(pin.Follow(escortGroup[0].Snapshot(),ArmyCoordinator.Now)?.Target.StartsWith("neotower|")==true,"Lost second map");
                    farmer.ReportTurnIns(21);
                    Check(pin.Follow(escortGroup[0].Snapshot(),ArmyCoordinator.Now)==null && !pin.Assigned,"Turn-in not released");
                    Check(secondPin.Follow(escortGroup[1].Snapshot(),ArmyCoordinator.Now)!=null,"Claim not released");
                    farmer.Set("FARMING","Next quest");
                    Check(secondPin.Follow(escortGroup[1].Snapshot(),ArmyCoordinator.Now)==null && !secondPin.Assigned,"Stage change not released");
                    farmer.Heartbeat("trygve|8008|r2|Left|3");
                    Check(pin.Follow(escortGroup[0].Snapshot(),ArmyCoordinator.Now)!=null,"Reacquire");
                    farmer.Heartbeat("");
                    var stalled=escortGroup[0].Snapshot();
                    long timeout=ArmyCoordinator.Now+76000;
                    stalled.People.Single(p=>p.Name=="P5").Pulse=timeout;
                    Check(pin.Follow(stalled,timeout)==null && !pin.Assigned,"Stalled farmer pinned forever");
                }
                Console.WriteLine("Quest escorts passed across kills, transfers, turn-ins, contention, stale targets and stage changes.");
                var anchors=fixedNames.Take(5).ToArray();
                var grow=fixedNames.Select((n,i)=>new ArmyCoordinator(Path.Combine(dir,"grow"),n,i<4,i==4,anchors)).ToArray();
                for(int i=0;i<5;i++)grow[i].Set(i==2?"NEEDS_HELP":"READY","Zubami");
                var small=grow[0].Poll(4,2,7,true);
                Check(small.Team.Length==5 && !grow[0].RegroupForGuests(small),"Five should proceed without guests");
                grow[5].Set("FARMING","prerequisites");
                grow[6].Set("NEEDS_HELP","Salek");
                Check(!grow[0].RegroupForGuests(small),"Unrelated guest forced regroup");
                grow[5].Set("NEEDS_HELP","Zubami");
                grow[6].Set("NEEDS_HELP","Zubami");
                Check(!grow[1].RegroupForGuests(small) && grow[0].RegroupForGuests(small) && grow[2].Interrupted(small),"Missing regroup");
                for(int i=0;i<5;i++)grow[i].Release(small,false);
                grow[2].Set("NEEDS_HELP","Zubami");
                var large=grow[0].Poll(4,2,7,true);
                Check(large.Team.Length==7 && large.Collectors.Length==3 && !grow[0].RegroupForGuests(large),"Regroup lost seats");
                Console.WriteLine("Zubami regroup passed from five to seven with the original collector.");
                var story=fixedNames.Select((n,i)=>new ArmyCoordinator(Path.Combine(dir,"story"),n,i<4,i==4,anchors)).ToArray();
                for(int i=0;i<5;i++)story[i].Set("READY","support");
                story[5].Set("NEEDS_HELP","Zubami");
                story[6].Set("FARMING","Void Chasm");
                story[6].Heartbeat("voidchasm|8008|r6|Left|2",null,"voidchasm");
                Check(ArmyCoordinator.Escort(story[0].Snapshot(),fixedNames[5],1,true)!=null,"Waiting guest cannot escort");
                var early=story[0].Poll(4,2,7,true);
                Check(early!=null && early.Team.Length==6 && !story[6].TryUnlock(),"Pre-Tundra blocked Zubami or story entered during wave");
                foreach(var n in early.Team.Skip(1))story[Array.IndexOf(fixedNames,n)].CheckIn(early);
                Check(story[1].WaveStatus(early).EndsWith("JOINED from "+fixedNames[0]),"Missing leader not identified");
                Check(File.ReadAllText(Path.Combine(dir,"story",early.Id,"wave.json")).Contains(fixedNames[0]),"Roster lost when leader absent");
                story[0].CheckIn(early);
                foreach(var n in early.Team.Skip(1))story[Array.IndexOf(fixedNames,n)].Mark(early,"COUNT_0_OK");
                Check(story[0].WaveStatus(early).EndsWith("COUNT_0_OK from "+fixedNames[0]),"Initial count failure hidden");
                foreach(string signal in new[]{"COUNT_0_OK","DECISION_0_OK","QUEST_OK","SETUP_OK","MAP_OK","READY_1_OK","PULL_1"})
                    foreach(var n in early.Team)story[Array.IndexOf(fixedNames,n)].Mark(early,signal);
                Check(story[0].WaveStatus(early).Contains("reached pull 1"),"Combat phase not detected");
                foreach(var n in early.Team)story[Array.IndexOf(fixedNames,n)].Release(early,true);
                Check(story[6].TryUnlock(),"Unlock admission after early wave");
                story[7].Set("NEEDS_HELP","Zubami");
                Check(story[0].Poll(4,2,7,true)==null,"Joined during Tundra transfer");
                story[6].Heartbeat("",null,"deleuzetundra");
                Check(!story[0].Needed(story[0].Snapshot()) && story[0].Poll(4,2,7,true)==null,"Tundra occupant ignored");
                story[6].Heartbeat("",null,"battleon");
                var late=story[0].Poll(4,2,7,true);
                Check(late!=null && late.Collectors.Single()==fixedNames[7],"No backtrack after map exit");
                foreach(var n in late.Team)story[Array.IndexOf(fixedNames,n)].Release(late,true);
                story[6].Set("NEEDS_HELP","Zubami");
                var returnWave=story[0].Poll(4,2,7,true);
                Check(returnWave!=null && returnWave.Collectors.Single()==fixedNames[6],"Late account lost clear");
                var replacementCarrier=new ArmyCoordinator(Path.Combine(dir,"story"),fixedNames[1],true,false,anchors);
                replacementCarrier.Set("READY","rejoined");
                Check(story[0].Interrupted(returnWave),"Active team did not record a restarted carrier");
                foreach(var n in returnWave.Team.Where(n=>n!=fixedNames[1]))story[Array.IndexOf(fixedNames,n)].Release(returnWave,false);
                story[6].Set("NEEDS_HELP","Zubami");
                Check(replacementCarrier.Poll(4,2,7,true)?.Collectors.Single()==fixedNames[6],"Carrier could not rejoin");
                Console.WriteLine("Tundra: early and catch-up waves, safe transfer, quest escorts, actual map exit and replacement carrier passed.");
                var group=fixedNames.Select((n,i)=>new ArmyCoordinator(Path.Combine(dir,"fixed"),n,i<4,i==4,anchors)).ToArray();
                for(int i=15;i>=0;i--)group[i].Set("FARMING","prereqs");
                for(int i=0;i<16;i++)Check(group[i].TryMap("map"+(i%3),7),"Unrelated prerequisites blocked");
                for(int i=0;i<7;i++)Check(group[i].TryMap("shared",7),"Farm full early");
                Check(!group[7].TryMap("shared",7),"Crowded farm");
                for(int i=5;i<16;i++)group[i].Set("NEEDS_HELP","Zubami");
                for(int i=0;i<4;i++)group[i].Set("READY","help");
                Check(group[5].Poll(4,2,7,true)==null,"Replaced busy emperor");
                group[4].Set("READY","help");
                var served=new HashSet<string>();
                for(int wave=0;wave<6;wave++){
                    var job=group[0].Poll(4,2,7,true);
                    Check(job!=null && job.Team.Take(5).SequenceEqual(anchors) && job.Team.Length==(wave<5?7:6),"5+2 roster");
                    foreach(var n in job.Team.Skip(5))Check(served.Add(n),"Repeated guest");
                    foreach(var n in job.Team)group[Array.IndexOf(fixedNames,n)].Release(job,true);
                }
                Check(served.Count==11,"Missed guest");
                foreach(var a in group)a.Set("FARMING","story");
                foreach(var a in group.Skip(3))a.Set("NEEDS_HELP","Gramiel");
                foreach(var a in group.Take(3))a.Set("READY","weekly help");
                Check(group[0].Poll(4,2,7,true)==null,"Unqualified Gramiel carriers");
                foreach(var a in group)a.SetGramielReady(true);
                served.Clear();
                for(int wave=0;wave<13;wave++){
                    var job=group[0].Poll(4,2,7,true);
                    Check(job!=null && job.Team.Take(3).SequenceEqual(anchors.Take(3)) && job.Team.Length==4 &&
                        served.Add(job.Team[3]),"3+1 roster");
                    foreach(var n in job.Team)group[Array.IndexOf(fixedNames,n)].Release(job,true);
                }
                Check(served.Count==13,"Missed fourth player");
                group[2].Set("NEEDS_HELP","Sarah");
                group[1].Set("NEEDS_HELP","Salek");
                group[3].Set("READY","available");group[4].Set("READY","available");
                group[7].Set("NEEDS_HELP","Sarah");group[10].Set("NEEDS_HELP","Salek");
                var mixed=group[0].Poll(4,2,7,true);
                Check(mixed!=null && mixed.Team.Length==6 && mixed.Team[5]==(mixed.Task=="Sarah"?fixedNames[7]:fixedNames[10])
                    && mixed.ResumeRequests.Length==1,"Mixed quests in guest seats");
                Console.WriteLine("Fixed rotation: 11 guests in six 5+2 waves, 13 in thirteen 3+1 waves, access and busy-core checks.");
                var stuck=fixedNames.Select((n,i)=>new ArmyCoordinator(Path.Combine(dir,"stuck"),n,i<4,i==4,anchors)).ToArray();
                for(int i=0;i<5;i++)stuck[i].Set("READY","help");
                stuck[5].Set("NEEDS_HELP","Zubami");
                var failed=stuck[0].Poll(4,2,7,true);
                stuck[0].Fail(failed);
                for(int i=0;i<4;i++)stuck[i].Release(failed,false);
                foreach(int i in new[]{4,5})
                {
                    stuck[i]=new ArmyCoordinator(Path.Combine(dir,"stuck"),fixedNames[i],false,i==4,anchors);
                    stuck[i].Set(i==4?"READY":"NEEDS_HELP","Zubami");
                }
                var recovery=stuck[0].Poll(4,2,7,true);
                Check(recovery!=null && recovery.Id!=failed.Id,"Restart left a failed job wedged");
                stuck[0].Fail(recovery);
                var stuckPath=Path.Combine(dir,"stuck","progress.json");
                var frozen=stuck[0].Snapshot();frozen.Current.FailedAt=ArmyCoordinator.Now-180000;
                File.WriteAllText(stuckPath,System.Text.Json.JsonSerializer.Serialize(frozen));
                Check(stuck[0].Poll(4,2,7,true)==null && stuck[0].Snapshot().Current==null,"Failed job was never retired");
                Console.WriteLine("Failed-wave recovery passed for restarted and unresponsive clients.");
                var chain=fixedNames.Select((n,i)=>new ArmyCoordinator(Path.Combine(dir,"chain"),n,i<4,i==4,anchors)).ToArray();
                foreach(var (boss,count) in new[]{("Zubami",5),("Gramiel",3)})
                {
                    foreach(var a in chain){a.SetGramielReady(true);a.Set("NEEDS_HELP",boss);}
                    var round=chain[0].Poll(4,2,7,true);int cleared=0;
                    while(round!=null)
                    {
                        var prior=round;
                        bool more=cleared+round.Collectors.Length<16;
                        cleared+=round.Collectors.Length;
                        if(more){
                            foreach(var a in chain.Take(count))Check(a.Handoff(prior,out var pending) && pending==null,"Handoff before guests left");
                        }
                        foreach(var guest in prior.Team.Skip(count))chain[Array.IndexOf(fixedNames,guest)].Release(prior,true);
                        if(!more)
                        {
                            foreach(var a in chain.Take(count)){Check(!a.Handoff(prior,out _),"Empty rotation");a.Release(prior,true);}
                            break;
                        }
                        foreach(var a in chain.Take(count)){
                            Check(a.Handoff(prior,out var assigned) && assigned!=null && assigned.Id!=prior.Id,"Dropped core");
                            if(round!=prior)Check(round.Id==assigned.Id,"Split handoff");
                            round=assigned;
                        }
                        Check(round.Team.Take(count).SequenceEqual(anchors.Take(count)) && round.Collectors.All(n=>!anchors.Take(count).Contains(n)),"Duplicate collector");
                    }
                    Check(cleared==16 && chain[0].Snapshot().Current==null && chain[0].Snapshot().People.All(m=>m.State=="FARMING"),"Did not resume after final group");
                }
                Console.WriteLine("Consecutive waves keep anchors, wait for confirmed exits and restore every collector.");
                var seats=names.Select((n,i)=>new ArmyCoordinator(Path.Combine(dir,"seats"),n,i<4,i==4)).ToArray();
                for(int i=0;i<16;i++)seats[i].EnqueueFarm("Master",i<5);
                System.Threading.Tasks.Parallel.For(0,16,i=>seats[i].TryFarmSeat(7));
                Check(seats[0].Snapshot().People.Where(x=>x.FarmSeat).Select(x=>x.Name).SequenceEqual(names.Take(7)),"Wrong first seven");
                Check(!seats[0].RetireIfIdle(false),"Retired while waiting");
                Check(seats[6].TryUnlock(),"Cannot start story");
                for(int i=0;i<6;i++)seats[i].Set("NEEDS_HELP","Zubami");
                Check(seats[1].Poll(4,2,7,true)==null,"Started Zubami during story");
                seats[6].Set("FARMING","Unlocked");
                var opening=seats[1].Poll(4,2,7,true);
                Check(opening!=null && !seats[6].TryUnlock(),"Story entered reserved Zubami room");
                foreach(var n in opening.Team.Skip(1))seats[Array.IndexOf(names,n)].Release(opening,true);
                for(int i=1;i<6;i++)seats[i].Set("NEEDS_HELP","Sarah");
                Check(seats[1].Poll(4,2,7,true)==null,"Started next group before last departure");
                seats[0].Release(opening,true);
                seats[0].Set("READY","checkpoint");
                var next=seats[1].Poll(4,2,7,true);
                Check(next!=null && next.Task=="Sarah","Next group did not start");
                foreach(var n in next.Team)seats[Array.IndexOf(names,n)].Release(next,true);
                for(int i=0;i<7;i++)seats[i].EnqueueFarm("Second",i<5);
                for(int i=15;i>=0;i--)Check(seats[i].TryFarmSeat(7)==(i>=7 && i<14),"Rotation did not respect FIFO");
                for(int i=7;i<14;i++)seats[i].Set("NEEDS_HELP","Zubami");
                var carrier=seats[0].Poll(4,2,7,true);
                Check(carrier!=null && carrier.Team.Length==7 && !seats[0].TryFarmSeat(7),"Queued carrier cannot help");
                foreach(var n in carrier.Team)seats[Array.IndexOf(names,n)].Release(carrier,true);
                for(int i=7;i<14;i++)seats[i].Set("COMPLETE","Done");
                for(int i=0;i<16;i++)if(i<5 || i>=14)Check(seats[i].TryFarmSeat(7),"Lost seat after helping");
                Check(!seats[5].TryFarmSeat(7),"Overbooked final wave");
                Console.WriteLine("Fixed room 8008: 16 clients, FIFO farm rotation, story and boss handoff, waiting carriers.");
                var army=names.Select((name,i)=>new ArmyCoordinator(dir,name,i<4)).ToArray();
                System.Threading.Tasks.Parallel.For(0,16,i=>army[i].Set(i<4?"READY":"FARMING","10789"));
                Check(army[0].Snapshot().People.Count==16,"Concurrent sign-in");
                army[6].Heartbeat("target1");
                army[5].Heartbeat("target2");
                var list=army[0].Snapshot();
                Check(ArmyCoordinator.Escort(list,"P0",0)?.Name=="P5" && ArmyCoordinator.Escort(list,"P1",0)?.Name=="P6"
                    && ArmyCoordinator.Escort(list,"P2",0)==null && ArmyCoordinator.Escort(list,"P0",1)?.Name=="P6","Escort routing");
                army[3].Set("ESCORT","ordinary material farm",false);
                army[12].Set("NEEDS_HELP","Salek");
                Check(army[0].Poll(4,2,7)==null,"Ordinary escort reserved for a boss");
                Check(!army[3].RetireIfIdle(false),"Ordinary escort exited while other clients farmed");
                army[12].Set("FARMING","Ordinary");
                army[3].Set("READY","Boss access");
                army[7].Set("BLOCKED","Level");
                army[5].Set("NEEDS_HELP","Zubami");
                var first=army[0].Poll(4,2,7);
                Check(first!=null && first.Team.Length==5 && first.Collectors.SequenceEqual(new[]{"P5"}),"Waited for unrelated accounts");
                Check(army[4].Poll(4,2,7)==null,"Interrupted TE farm");
                army[6].Set("NEEDS_HELP","Sarah");
                foreach(var name in first.Team) {
                    var a=army[Array.IndexOf(names,name)];
                    a.Mark(first,"COUNT"); Check(a.Seen(first,"COUNT",Array.IndexOf(first.Team,name)),"Missing signal");
                    a.Release(first,true);
                }
                army[4].Set("NEEDS_HELP","Sarah");
                army[8].Set("NEEDS_HELP","Sarah");
                var second=army[4].Poll(4,2,7);
                Check(second!=null && second.Task=="Sarah" && second.Team.Length==6 && second.Collectors.Contains("P6"),"Queue size or order");
                Check(!army[0].Seen(second,"COUNT",0),"Stale progress");
                army[0].Fail(second);
                Check(!army[1].Active(second),"Missing cancellation");
                foreach(var name in second.Team)army[Array.IndexOf(names,name)].Release(second,false);
                army[4].Set("READY","Emperor");
                army[9].Set("NEEDS_HELP","Sarah");
                var third=army[0].Poll(4,2,7);
                Check(third.Team.Length==7 && third.Team.Contains(names[4]) && !third.Team.Contains("P7"),"Five helpers plus two");
                var replacement=new ArmyCoordinator(dir,"P0",true);
                replacement.Set("READY","restart");
                Check(!army[1].Active(third),"Restarted helper did not invalidate job");
                bool rejected=false;try{army[0].Set("READY","old");}catch(InvalidOperationException){rejected=true;}
                Check(rejected,"Old process took over");

                var slow=names.Select((n,i)=>new ArmyCoordinator(Path.Combine(dir,"priority"),n,i<4,i==4)).ToArray();
                for(int i=0;i<4;i++)slow[i].Set("FARMING","material run");
                for(int i=5;i<10;i++)slow[i].Set("NEEDS_HELP","Sarah");
                Check(slow[5].Poll(4,2,7,true)==null,"No opportunity for active mains to join");
                for(int i=0;i<4;i++)slow[i].Set("READY","checkpoint");
                var priorityJob=slow[0].Poll(4,2,7,true);
                Check(priorityJob!=null && priorityJob.Team.Take(4).All(n=>names.Take(4).Contains(n)),"Did not prefer mains");
                Check(!slow[0].ResumeFarm("material run",true),"Left during reserved encounter");
                foreach(var n in priorityJob.Team)slow[Array.IndexOf(names,n)].Release(priorityJob,true);
                Check(slow[0].ResumeFarm("material run",true),"Did not resume own work");
                // A carrier can collect its own item without vacating its combat seat.
                var both=names.Select((n,i)=>new ArmyCoordinator(Path.Combine(dir,"together"),n,i<4,i==4)).ToArray();
                int[] credits=new int[16];
                var bosses=new[]{"Zubami","Salek","Sarah"};
                for(int i=15;i>=0;i--) both[i].Set("NEEDS_HELP",bosses[0]);
                int groups=0;
                while(credits.Any(x=>x<12) && groups++<200)
                {
                    var j=both[0].Poll(4,2,7,true);
                    Check(j!=null && j.Team.Length is >=5 and <=7 && j.Team.Distinct().Count()==j.Team.Length,"Shared queue stalled or overfilled");
                    Check(j.Team.Take(4).Order().SequenceEqual(names.Take(4)) && j.Team[4]==names[4],"Mains and TE lost priority");
                    if(groups==1)Check(j.Collectors.Length==7,"Opening fight should credit all seven");
                    foreach(var n in j.Team)
                    {
                        int i=Array.IndexOf(names,n);
                        bool wants=credits[i]<12 && bosses[credits[i]%3]==j.Task;
                        Check(j.Collectors.Contains(n)==wants,"Incorrect credit assigned");
                        Check(both[i].Poll(4,2,7,true)?.Id==j.Id,"Shared job mismatch");
                        both[i].Release(j,true);
                        if(wants)
                        {
                            credits[i]++;
                            if(credits[i]<12)both[i].Set("NEEDS_HELP",bosses[credits[i]%3]);
                            else both[i].Set("READY","support",false);
                        }
                    }
                }
                Check(credits.All(x=>x==12),"Every account must get all twelve drops");
                Check(both.All(a=>a.RetireIfIdle(false)),"Shared queue never drained");
                Console.WriteLine($"Nachtborn: {credits.Sum()} drops across all 16 accounts in {groups} groups.");
                var mix=names.Select((n,i)=>new ArmyCoordinator(Path.Combine(dir,"mixed"),n,i<4,i==4)).ToArray();
                mix[9].Set("NEEDS_HELP","Sarah");
                for(int i=0;i<4;i++)mix[i].Set("NEEDS_HELP","Salek");
                var m=mix[9].Poll(4,2,7,true);
                Check(m!=null && m.Task=="Sarah" && m.Collectors.SequenceEqual(new[]{"P9"}),"Wrong boss selected");
                foreach(var a in new[]{0,1,2,3,9})mix[a].Release(m,true);
                Check(mix[0].Snapshot().People.Where(x=>x.Helper).All(x=>x.State=="NEEDS_HELP" && x.Task=="Salek"),"Lost a pending request while helping");
                mix[9].Set("READY","support");
                var salek=mix[9].Poll(4,2,7,true);
                Check(salek!=null && salek.Collectors.Length==4,"Lost carrier credit");
                // Simulate four turn-ins on each of twelve accounts without a global barrier.
                var queue=names.Select((n,i)=>new ArmyCoordinator(Path.Combine(dir,"waves"),n,i<4,i==4)).ToArray();
                var stages=new[]{"Zubami","Salek","Sarah"};
                int[] progress=new int[16];
                for(int i=0;i<16;i++)queue[i].Set(i<4?"READY":i==15?"BLOCKED":"NEEDS_HELP",stages[0]);
                int waves=0;
                while(progress.Skip(4).Any(x=>x<12) && waves++<150)
                {
                    var job=queue[0].Poll(4,2,7);
                    Check(job!=null && job.Team.Length<=7 && job.Collectors.Length<=2,"Wave not dispatched");
                    Check(job.Collectors.All(n=>stages[progress[Array.IndexOf(names,n)]%3]==job.Task),"Mixed objectives");
                    if(waves==3)queue[15].Set("NEEDS_HELP",stages[0]);
                    foreach(string n in job.Team) {
                        int i=Array.IndexOf(names,n);
                        Check(queue[i].Poll(4,2,7)?.Id==job.Id,"Divergent assignment");
                        queue[i].Release(job,true);
                        if(job.Collectors.Contains(n)) {
                            progress[i]++;
                            if(progress[i]==12)queue[i].Set("READY","Done",false);
                            else queue[i].Set("NEEDS_HELP",stages[progress[i]%3]);
                        }
                    }
                }
                Check(progress.Skip(4).All(v=>v==12),"Missing collector credit");
                Check(queue.All(a=>a.RetireIfIdle(false)),"Unable to finish");
                Console.WriteLine("Army verified 144 individual boss requests in "+waves+" groups.");
            }
        }
        """;
        exercise=exercise.Replace("/* production helm recovery */",helm);
        using var ms=new MemoryStream();
        var emit=CSharpCompilation.Create("Army_"+Guid.NewGuid().ToString("N"),[CSharpSyntaxTree.ParseText(code+"\n"+exercise)],Audit.Platform.Append(MetadataReference.CreateFromFile(typeof(ForgeReadiness).Assembly.Location)),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)).Emit(ms);
        if(!emit.Success)throw new Exception(string.Join("\n",emit.Diagnostics));
        var tmp=Directory.CreateTempSubdirectory("ArmyTest-");
        try{Assembly.Load(ms.ToArray()).GetType("ArmyExercise")!.GetMethod("Run")!.Invoke(null,[tmp.FullName]);}
        finally{tmp.Delete(true);}
        Console.WriteLine("Army passed: 16 registrations, early dispatch, blocked account, partial readiness, isolated failure, restart.");
    }
}
