using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Reflection;
static class HollowbornChecks
{
    public static void Run(string root,string ownership)
    {
        string code=File.ReadAllText(Path.Combine(root,"NachtsUltras-ClassData/working/Nachtborn/NachtbornSession.cs"));
        var src=CSharpSyntaxTree.ParseText(code).GetRoot();
        var only=File.ReadAllText(Path.Combine(root,"NachtsUltras-ClassData/working/Nachtborn/0HollowbornArchfiendNacht.cs"));
        var loot=CSharpSyntaxTree.ParseText(only).GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>()
            .Single(c=>c.Identifier.Text=="ArchfiendLoot");
        if(only.Contains("NachtbornMaster") || only.Contains("GramielWeekly(") || !only.Contains("10793") ||
           !only.Contains("\"NachtbornArchfiend\"") || !only.Contains("toInv:false"))throw new Exception("Archfiend scope");
        var progress=src.DescendantNodes().OfType<ClassDeclarationSyntax>().Single(c=>c.Identifier.Text=="NachtbornProgress");
        var purgatory=src.DescendantNodes().OfType<MethodDeclarationSyntax>().Single(c=>c.Identifier.Text=="Purgatory");
        var start=src.DescendantNodes().OfType<MethodDeclarationSyntax>().Single(c=>c.Identifier.Text=="Start");
        var hunt=src.DescendantNodes().OfType<MethodDeclarationSyntax>().Single(c=>c.Identifier.Text=="Hunt");
        string test="using System.IO;using System;using System.Linq;using System.Collections.Generic;"+loot+"\n"+progress+"""
        public static class ClientFileSources { public static string SkuaOptionsDIR=""; }
        public class NachtuaUltraCore {public bool ValidateFunctionBasedSkillsDisabled()=>true;}
        public static class UltraCompositions {public static bool IsEmperorOwner(string n)=>n=="Example05";}
        public class ArmyAssist:IDisposable
        {
            public bool carrier,complete,served;public int checks;
            public ArmyAssist(string label,int room,int index,bool main,bool te,int min,int guests,int size,Action fight,bool sharedCredit,string[] regulars)
            {if(!sharedCredit)throw new Exception("Dedicated mode");carrier=main;}
            public void WaitForFarm(string n,bool canFight){}
            public void Checkpoint(bool boss){checks++;}
            public void Serve(bool canFight){served=true;}
            public void Complete(){complete=true;}
            public void Dispose(){}
            public void Block(string message){throw new Exception(message);}
        }
        public class SessionFixture
        {
            static SessionFixture current;
            public string Me,phase;
            public SessionFixture Bot=>this; public SessionFixture Player=>this; public SessionFixture Core=>this;
            public SessionFixture Inventory=>this;
            public bool ShouldExit=false,priority,bossMode,bossReady;
            public int Level=100,pulls,inventory,calls;
            public int GetQuantity(string name)=>inventory;
            public bool CheckInventory(string name,int quantity)=>inventory>=quantity;
            public ArmyAssist army;
            public void Fight(){} public void Stage(string n,bool early){} public void Access(){}
            public void Log(string s){} public void SetOptions(bool x=true){}
            public void Require(bool yes,string why){if(!yes)throw new Exception(why);}
            public bool Done(int id)=>true;
            public void Run(bool bosses,int limit=15)
            {
                Start("test",()=>{
                    calls++;
                    var amounts=new List<int>();
                    Hunt("Hollow Soul",53,false,n=>{amounts.Add(n);inventory=n;});
                    if(!amounts.SequenceEqual(priority?new[]{20,40,53}:new[]{53}))throw new Exception("Broken batch progress");
                    Hunt("temp",53,true,n=>{if(n!=53)throw new Exception("Temporary quest split");});
                },bosses,8008,limit);
            }
        """+start+"\n"+hunt+"""
        }
        public class FiendsPurgatory {public void EnsureRequirements(){}}
        public class RunFixture {
            public RunFixture Core=>this;public RunFixture Bot=>this;public RunFixture Quests=>this;public RunFixture army=>this;
            public bool ShouldExit=false, accept=true, active=false, turn=false;
            public string phase="",miss="";
            public List<string> BankingBlackList=new(),requests=new();
            public HashSet<string> bag=new();
            public void Stage(string label){}
            public void Log(string message){}
            public void Require(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}
            public bool InBag(string item)=>bag.Contains(item);
            public bool Has(string item)=>bag.Contains(item);
            public bool CheckInventory(string item)=>item!=miss;
            public bool IsInProgress(int id)=>id==10790 && active;
            public void EnsureAccept(int id){active=accept;}
            public bool LastInterrupted {get;private set;}
            public int disconnects,turns;
            public bool Request(string task){
                requests.Add(task);
                LastInterrupted=disconnects>0;
                if(LastInterrupted){disconnects--;return false;}
                if(task!=miss)bag.Add(NachtbornProgress.Drops[task]);
                return task!=miss;
            }
            public bool EnsureComplete(int id)=>EnsureCompleteChoose(id,new[]{"roll"});
            public bool EnsureCompleteChoose(int id,string[] items){
                if(!active || !NachtbornProgress.CanTurnIn(active,InBag))throw new Exception("Premature turn-in");
                turns++;turn=true;active=false;bag.Add(items.Single());
                foreach(string drop in NachtbornProgress.Drops.Values)bag.Remove(drop);
                return true;
            }
            public bool Run(string item){try{Purgatory(item,()=>{});return true;}catch(InvalidOperationException){return false;}}
        """+purgatory+"""
        }
        public static class Exercise
        {
            public static void Run()
            {
                void Check(bool ok){if(!ok)throw new Exception("Hollowborn routing");}
                var rewards=new List<ArchfiendLoot>();
                foreach(string kind in new[]{"Sword","Armor","Helm","Cape","Pet","Rifle","Gauntlet","Staff"})
                {
                    Check(ArchfiendLoot.Bankable(kind,true,false,false,false));
                    Check(!ArchfiendLoot.Bankable(kind,false,false,false,false));
                    Check(!ArchfiendLoot.Bankable(kind,true,true,false,false));
                    Check(!ArchfiendLoot.Bankable(kind,true,false,true,false));
                    Check(!ArchfiendLoot.Bankable(kind,true,false,false,true));
                }
                foreach(string other in new[]{"Class","Resource","Note","QuestItem","ServerUse","House","Item","Unknown"})
                    Check(!ArchfiendLoot.Bankable(other,true,false,false,false));
                foreach(var (id,count) in new[]{(10789,5),(10790,7),(10791,6),(10792,7),(10793,14)})
                {
                    var rows=Enumerable.Range(1,count).Select(i=>new ArchfiendLoot(id,id*100+i,(id,i) switch
                    {
                        (10790,5)=>"Hollowborn Makai Pet",(10790,6)=>"Hollowborn Hooded Makai Pet",
                        (10790,7)=>"Hollowborn Makai Battle Pet",(10791,6)=>"Hollowborn Oblivion Blade Battle Pet",
                        (10792,7)=>"Hollowborn Battlefiend of Nulgath",(10792,1)=>"Hollowborn Archfiend",
                        _=>"Choice "+i
                    },id==10793 && (i==11 || i==12))).ToArray();
                    ArchfiendLoot.Validate(id,rows,true);
                    ArchfiendLoot.Validate(id,rows,false);
                    bool rejected=false;
                    try{ArchfiendLoot.Validate(id,rows.Skip(1).ToArray(),true);}catch(InvalidOperationException){rejected=true;}
                    Check(rejected);rewards.AddRange(rows);
                }
                var got=new HashSet<int>();
                var need=()=>ArchfiendLoot.Missing(rewards,got,10790,false);
                Check(rewards.Count==39 && rewards.Count(r=>r.Eligible(false))==34 && !ArchfiendLoot.Roll(need(),0,0));
                got.UnionWith(rewards.Where(x=>!x.Pet).Select(x=>x.Id));
                Check(need().Length==2 && ArchfiendLoot.Roll(need(),50,0) && !ArchfiendLoot.Roll(need(),2,2));
                got.UnionWith(need().Select(x=>x.Id));
                Check(!ArchfiendLoot.Roll(need(),0,0) && ArchfiendLoot.Missing(rewards,got,10790,true).Length==1);
                var pet=new RunFixture{active=true};
                pet.bag.Add("Blighted Zubami Badge");
                Check(pet.Run("") && pet.turns==1 && pet.requests.SequenceEqual(new[]{"Salek","Sarah"}));
                var petFail=new RunFixture{miss="Sarah"};
                Check(!petFail.Run("") && petFail.turns==0);
                Console.WriteLine("Archfiend-only passed: 39 rewards, 34 free, banked choices, incomplete catalogs, random rolls and partial boss credit.");
                var reject=new RunFixture{accept=false};
                Check(!reject.Run("A") && !reject.turn && reject.requests.Count==0);
                var req=new RunFixture{miss=NachtbornProgress.Items.First()};
                Check(!req.Run("A") && !req.active && !req.turn);
                var interrupted=new RunFixture{disconnects=2};
                Check(interrupted.Run("A") && interrupted.turns==1 && interrupted.requests.SequenceEqual(new[]{"Zubami","Zubami","Zubami","Salek","Sarah"}));
                var absent=new RunFixture{disconnects=9};
                Check(!absent.Run("A") && absent.turns==0 && absent.requests.Count==4);
                Console.WriteLine("Interrupted requests recovered with one turn-in and stopped after four misses.");
                var dropped=new RunFixture{miss="Sarah"};
                Check(!dropped.Run("A") && !dropped.turn && dropped.requests.SequenceEqual(new[]{"Zubami","Salek","Sarah","Sarah"}));
                dropped.miss="";Check(dropped.Run("A") && dropped.turn && dropped.requests.Last()=="Sarah" && dropped.requests.Count==5);
                var all=new RunFixture();
                foreach(string reward in new[]{"One","Two","Three","Four"})Check(all.Run(reward) && all.Has(reward));
                Check(all.requests.Count==12);
                var bag=new HashSet<string>();
                Check(NachtbornProgress.Pending(false,bag.Contains).Length==0);
                var fresh=NachtbornProgress.Pending(true,bag.Contains);
                Check(fresh.SequenceEqual(new[]{"Zubami","Salek","Sarah"}));
                bag.Add("Spoil of Salek");
                Check(NachtbornProgress.Pending(true,bag.Contains).SequenceEqual(new[]{"Zubami","Sarah"}));
                bag.Add("Blighted Zubami Badge");bag.Add("Sarah's Souvenir");
                Check(NachtbornProgress.Pending(true,bag.Contains).Length==0);
                Check(!NachtbornProgress.CanTurnIn(false,bag.Contains) && NachtbornProgress.CanTurnIn(true,bag.Contains));
                bag.Remove("Sarah's Souvenir");Check(!NachtbornProgress.CanTurnIn(true,bag.Contains));
                var roster=NachtbornProgress.Roster(new[]{"Carry:Accounts=","Carry:CarryPool=Example01,Example02,Example03,Example04"});
                foreach(var n in roster.accounts)
                foreach(bool boss in new[]{true,false})
                {
                    var f=new SessionFixture{Me=n};
                    f.Run(boss);
                    Check(f.calls==1 && f.army.served && f.army.complete && f.army.carrier==roster.pool.Contains(n));
                }
                var saved=new SessionFixture{Me="Example01"};
                saved.Run(true,1500);
                Check(saved.calls==1 && saved.pulls==1500 && saved.army.complete);
                var hundred=new SessionFixture{Me="Example04"};hundred.Run(true,100);
                Check(hundred.calls==1 && hundred.pulls==100 && hundred.army.complete);
                var bad=new SessionFixture{Me="Example01"};bad.Run(true,0);Check(bad.calls==0);
                Check(roster.pool.Length==4 && roster.accounts.Except(roster.pool).Count()==12 && !roster.pool.Contains("Example05"));
                Check(!NachtbornProgress.Roster(new[]{"Carry:Accounts=","Carry:Exclude=Example06"}).accounts.Contains("Example06"));
                Check(NachtbornProgress.Roster(new[]{"Carry:Accounts=Foo,Bar","Carry:CarryPool=Foo"}).accounts.SequenceEqual(new[]{"Foo","Bar"}));
            }
        }
        """;
        using var ms=new MemoryStream();
        var emit=CSharpCompilation.Create("Hollowborn_"+Guid.NewGuid().ToString("N"),[CSharpSyntaxTree.ParseText(test)],Audit.Platform,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)).Emit(ms);
        if(!emit.Success)throw new Exception(string.Join("\n",emit.Diagnostics));
        Assembly.Load(ms.ToArray()).GetType("Exercise")!.GetMethod("Run")!.Invoke(null,null);
        Console.WriteLine("Nachtborn passed: 16 personal callbacks for both boss and ordinary jobs, batch resumption, overrides, exclusions, active quest, missing and partial drops.");
    }
}
