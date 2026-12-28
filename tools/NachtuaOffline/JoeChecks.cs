using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System.Reflection;

// Execute Joe's actual checkpoint with an offline player and game-action recorder.
static class JoeChecks
{
    public static void Run(string root)
    {
        CheckCarryAdmission(root);
        var source=File.ReadAllText(Path.Combine(root,"deliverables/OptimizedJoe/Scripts/Other/FarmJoeKits/CoreFarmerJoeOptimized.cs"));
        int first=source.IndexOf("    private void DailyUltraCheckpoint()",StringComparison.Ordinal);
        var checkpoint=source[first..source.IndexOf("    private static bool AnyRank10",first,StringComparison.Ordinal)];
        int milestone=source.IndexOf("    private void Handlelevel80()",StringComparison.Ordinal);
        checkpoint+=source[milestone..source.IndexOf("    #endregion Leve 30-75",milestone,StringComparison.Ordinal)];
        string scenario="""
        using System;
        using System.Collections.Generic;
        using System.Linq;
        public sealed class JoeScenario
        {
            JoeScenario escort=>this;
            bool pausedForDaily;
            void Pause(bool pause)=>pausedForDaily=pause;
            static JoeScenario current=null!;
            public JoeScenario(){current=this;}
            JoeScenario Bot=>this; JoeScenario Player=>this; JoeScenario Quests=>this;
            JoeScenario Core=>this; JoeScenario Daily=>this; JoeScenario Config=>this;
            JoeScenario LOO=>this; JoeScenario SC=>this; JoeScenario AP=>this; JoeScenario LR=>this;
            JoeScenario ExaltedApotheosisPreReqs=>this; JoeScenario SoW=>this;
            int Level=52,Room=0;
            string Username=>"Recruit";
            bool ShouldExit=false,RunUltras=false,Member=false,BlockedTower=false,BlockedPyro=false,Carry=false;
            JoeScenario Bb=>this;
            JoeScenario VHL=>this;
            int blood=0,roents=0;
            bool blockedOrder=false;
            bool cycle=false;
            HashSet<int> completed=new(),daily=new();
            HashSet<string> owned=new(StringComparer.OrdinalIgnoreCase);
            List<string> actions=new();
            string[] roster={"","","",""};
            T Get<T>(params string[] keys)
            {
                var key=keys.Last();
                object value=key switch{
                    "RunDailyUltras"=>RunUltras,"CarryMode"=>Carry,"PrivateRoomNumber"=>Room,
                    "RunUltraTyndarius"=>true,
                    "ManagerCycle"=>cycle,
                    _ when key.StartsWith("player")=>roster[int.Parse(key.Substring(6))-1],
                    _=>throw new Exception("Unexpected setting "+key)};
                return (T)value;
            }
            bool HasBeenCompleted(int id)=>id==793?Member:completed.Contains(id);
            bool IsDailyComplete(int id)=>daily.Contains(id);
            bool CheckInventory(string item,int quant=1,bool toInv=true)=>item switch{
                "Elders' Blood"=>blood>=quant,"Roentgenium of Nulgath"=>roents>=quant,_=>owned.Contains(item)};
            bool AnyRank10(string[] items)=>items.Any(owned.Contains);
            bool OwnsAnyClass(params string[] items)=>AnyRank10(items);
            void Sleep(int ms)=>throw new Exception("Unexpected wait");
            void Logger(string text){}
            void SetClass(){}
            void EldersBlood(){actions.Add("Blood");daily.Add(802);blood++;}
            void VHLChallenge(int target)
            {
                Check(target==15 && blood>0,"VHL challenge without materials");
                actions.Add("Challenge");int turnIns=Math.Min(target-roents,blood);roents+=turnIns;blood-=turnIns;
            }
            void GetVHL()
            {
                Check(roents>=15 && (blood>=2 || owned.Contains("Void Crystal B")),"Premature VHL merge");
                actions.Add("Highlord");owned.Add("Void Highlord");
            }
            void DagesScrollFragment(){actions.Add("Scroll");daily.Add(3596);}
            void GetLoO(){
                actions.Add("Order");
                if(blockedOrder)return;
                int next=Enumerable.Range(7156,10).First(id=>!completed.Contains(id));
                daily.Add(next);completed.Add(next);
            }
            void GetAP(){actions.Add("AP");owned.Add("ArchPaladin");}
            void GetSC(){actions.Add("SC");owned.Add("StoneCrusher");}
            void GetLR(bool rank){actions.Add("LR");owned.Add("Legion Revenant");}
            void PreReqs()=>actions.Add("Apotheosis");
            void Tyndarius(){actions.Add("Fire");completed.Add(8243);}
            void Pyromancer(){actions.Add("Pyro");if(!BlockedPyro)owned.Add("Pyromancer");}
            void GetClass(){Check(owned.Contains("Pyromancer"),"Missing Pyromancer");actions.Add("Blaze");owned.Add("Blaze Binder");}
            class ExaltiaTower {public void StoryLine(){current.actions.Add("Timeinn");if(!current.BlockedTower)current.completed.Add(8151);}}
            class AllUltrasNacht
            {
                public bool HasAnyDailyUltraEnabledForFarmerJoe()=>true;
                public bool HasDailyUltraPendingForFarmerJoe()=>true;
                public void RunDailyOnlyFromFarmerJoe()=>current.actions.Add("Fight");
                public void RunManagerCycle(bool carrier){Check(!carrier && current.pausedForDaily,"Joe daily handoff overlaps a farm");current.actions.Add("Offer");}
            }
            /* checkpoint */
            static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
            public static void Run()
            {
                foreach(int level in new[]{52,58})
                {
                    var recruit=new JoeScenario{Level=level};
                    if(level==58){recruit.completed.Add(7156);recruit.completed.Add(7157);}
                    recruit.DailyUltraCheckpoint();
                    Check(recruit.actions.Contains("Order") && recruit.actions.Contains("Scroll") &&
                        !recruit.actions.Contains("Fight") && !recruit.actions.Contains("LR"),"Early daily prep");
                    recruit.Level=61;recruit.DailyUltraCheckpoint();
                    Check(recruit.actions.Contains("Timeinn"),"Solo Joe skipped Timeinn at level 61");
                    Check(recruit.actions.Contains("Blaze"),"Blaze Binder skipped");
                    recruit.Level=70;recruit.DailyUltraCheckpoint();
                    Check(recruit.actions.Contains("SC") && recruit.actions.Contains("AP"),"Solo Joe skipped a class");
                    recruit.Level=80;recruit.DailyUltraCheckpoint();
                    Check(!recruit.actions.Contains("LR") && !recruit.actions.Contains("Fight"),"Non-member or solo gate failed");
                    Check(recruit.actions.Count(a=>a=="Order")==1,"Repeated daily before reset");
                    Check(recruit.daily.Contains(level==58?7158:7156),"Order chain did not resume");
                    recruit.daily.Clear();recruit.DailyUltraCheckpoint();
                    Check(recruit.actions.Count(a=>a=="Order")==2,"Missed next daily after reset");
                }
                var member=new JoeScenario{Level=80,Member=true};
                member.owned.UnionWith(new[]{"ArchPaladin","Lord of Order","StoneCrusher"});
                member.DailyUltraCheckpoint();
                Check(member.actions.Contains("LR") && !member.actions.Any(a=>a is "SC" or "Order" or "AP" or "Fight"),"Member or owned classes");
                member.RunUltras=true;member.DailyUltraCheckpoint();
                Check(!member.actions.Contains("Fight"),"Invalid room or blank roster launched");
                member.Room=8008;member.roster=new[]{"Recruit","B","B","C"};member.DailyUltraCheckpoint();
                Check(!member.actions.Contains("Fight"),"Duplicate roster launched");
                member.roster=new[]{"A","B","C","D"};member.DailyUltraCheckpoint();
                Check(!member.actions.Contains("Fight"),"Nonparticipant launched");
                member.roster[0]="Recruit";member.DailyUltraCheckpoint();
                Check(member.actions.Count(a=>a=="Fight")==1,"Valid opt-in should delegate once");
                var carry=new JoeScenario{Level=61,RunUltras=true,Carry=true};
                carry.DailyUltraCheckpoint();
                Check(!carry.actions.Contains("Fight"),"Carry accepted invalid room");
                carry.Room=8008;carry.DailyUltraCheckpoint();
                Check(carry.actions.Contains("Fight"),"Carry unnecessarily required fixed slots");
                var managed=new JoeScenario{Level=61,cycle=true,Room=8008};
                managed.DailyUltraCheckpoint();
                Check(!managed.actions.Contains("Offer"),"Disabled daily setting ignored");
                managed.RunUltras=true;managed.DailyUltraCheckpoint();
                Check(managed.actions.Count(a=>a=="Offer")==1 && !managed.actions.Contains("Fight") && !managed.actions.Contains("Apotheosis"),"Unmatched recruit should return to progression");
                Check(!managed.pausedForDaily,"Ordinary help left paused");
                var blocked=new JoeScenario{Level=80,BlockedTower=true,BlockedPyro=true,RunUltras=true,Room=8008,roster=new[]{"A","B","C","Recruit"}};
                blocked.DailyUltraCheckpoint();blocked.DailyUltraCheckpoint();
                Check(blocked.actions.Contains("SC") && blocked.actions.Contains("AP") && !blocked.actions.Contains("Fight"),"Blocked access should allow classes only");
                Check(blocked.actions.Count(a=>a=="Pyro")==1 && blocked.actions.Count(a=>a=="Timeinn")==1,"Immediate retry after blocked prep");
                var early=new JoeScenario{Level=30};
                early.DailyUltraCheckpoint();
                Check(early.actions.SequenceEqual(new[]{"Blood","Scroll"}),"Level 30 should only collect materials");
                var highlord=new JoeScenario{Level=80};
                highlord.DailyUltraCheckpoint();
                Check(!highlord.actions.Contains("Challenge"),"VHL ran before its milestone");
                highlord.Handlelevel80();
                highlord.DailyUltraCheckpoint();
                highlord.DailyUltraCheckpoint();
                Check(highlord.actions.Count(a=>a=="Challenge")==1,"VHL should consume available blood once");
                highlord.daily.Clear();highlord.DailyUltraCheckpoint();
                Check(highlord.actions.Count(a=>a=="Challenge")==2,"VHL did not resume after reset");
                highlord.roents=15;
                highlord.daily.Clear();highlord.DailyUltraCheckpoint();
                Check(!highlord.actions.Contains("Highlord"),"Crystal B needs two blood");
                highlord.daily.Clear();highlord.DailyUltraCheckpoint();
                highlord.daily.Clear();highlord.DailyUltraCheckpoint();
                Check(highlord.actions.Count(a=>a=="Highlord")==1 && highlord.blood==2,"VHL did not finish or continued collecting");
                var stopped=new JoeScenario{ShouldExit=true,Level=100,Member=true,RunUltras=true};
                stopped.DailyUltraCheckpoint();
                Check(stopped.actions.Count==0,"Stop ignored");
                var gated=new JoeScenario{Level=58,blockedOrder=true};
                gated.DailyUltraCheckpoint();gated.DailyUltraCheckpoint();
                Check(gated.actions.Count(a=>a=="Order")==1,"Locked Order chain retried immediately");
                gated.retryAfter["Lord of Order"]=DateTime.MinValue;gated.blockedOrder=false;
                gated.DailyUltraCheckpoint();
                Check(gated.daily.Contains(7156),"Locked Order chain did not recover");
                Console.WriteLine("Joe checkpoint passed: recruits, resets, VHL, blocked goals, Legion, roster, opt-in and stop.");
            }
        }
        """;
        using var ms=new MemoryStream();
        var emit=CSharpCompilation.Create("Joe_"+Guid.NewGuid().ToString("N"),
            [CSharpSyntaxTree.ParseText(scenario.Replace("/* checkpoint */",checkpoint))],Audit.Platform,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)).Emit(ms);
        if(!emit.Success)throw new Exception(string.Join("\n",emit.Diagnostics));
        Assembly.Load(ms.ToArray()).GetType("JoeScenario")!.GetMethod("Run")!.Invoke(null,null);
    }

    private static void CheckCarryAdmission(string root)
    {
        string path=Path.Combine(root,"deliverables/OptimizedJoe/Scripts/NachtsUltras");
        string runner=File.ReadAllText(Path.Combine(path,"CarryRunner.cs"));
        var members=CSharpSyntaxTree.ParseText(runner).GetRoot().DescendantNodes()
            .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.ClassDeclarationSyntax>()
            .First(c=>c.Identifier.Text=="CarryRunner").Members;
        string selected=string.Join("\n",members.Where(m=>m switch {
            Microsoft.CodeAnalysis.CSharp.Syntax.ClassDeclarationSyntax c=>c.Identifier.Text=="Host",
            Microsoft.CodeAnalysis.CSharp.Syntax.MethodDeclarationSyntax method=>method.Identifier.Text is "Run" or "SplitNames",
            _=>false
        }));
        const string fixture="""
        using System;
        using System.Collections.Generic;
        using System.Linq;
        public class RunnerProbe
        {
            /* implementation */
            class CoreBots {
                public static CoreBots Instance=new();
                public string Username()=>"Recruit";
                public void Logger(string msg,string prefix,bool messageBox=false,bool stopBot=false){
                    if(messageBox||stopBot)throw new Exception("Joe must not stop or show a modal");
                }
            }
            class IScriptInterface {
                public static IScriptInterface Instance=new();
                public bool ShouldExit=>false;
                public void Sleep(int ms){}
            }
            static string[] activeRolePriorityAccounts=Array.Empty<string>();
            static string[] ResolveRolePriority(string s)=>Array.Empty<string>();
            static int ReadInt(Host h,string k,int fallback)=>10;
            static int open,rounds,listeners;
            static string[] online=Array.Empty<string>();
            class PartyPresence : IDisposable {
                public static PartyPresence Start(string kind,string user){open++;return new();}
                public IEnumerable<string> Members(string[] exclude)=>online;
                public void Dispose(){open--;}
            }
            class TeamParty {
                public static void Listen(string[] accounts){listeners++;}
                public static void StopListening(){listeners--;}
            }
            static void RunRounds(Host host,string user,string[] accounts,long started,bool autoParty){rounds++;}
            public static void Verify(){
                void Test(string names,int expected,bool stop=false){
                    rounds=0;
                    var host=new Host{Read=k=>k=="Accounts"?names:"",Stop=()=>stop};
                    typeof(Host).GetField("DeferIncomplete")?.SetValue(host,true);
                    Run(host);
                    if(rounds!=expected||open!=0||listeners!=0)throw new Exception("Incorrect carry admission or cleanup");
                }
                Test("auto",0);
                online=new[]{"Recruit","B","C"};
                Test("",0);
                Test("Recruit,B,b,C",0);
                Test("A,B,C,D",0);
                Test("Recruit,B,C,D",0,true);
                Test("Recruit,B,C,D",1);
                online=new[]{"Recruit","B","C","D"};
                Test("auto",1);
                Test("auto",0,true);
                Console.WriteLine("Joe carry admission passed.");
            }
        }
        """;
        using var ms=new MemoryStream();
        var result=CSharpCompilation.Create("Carry_"+Guid.NewGuid().ToString("N"),
            [CSharpSyntaxTree.ParseText(fixture.Replace("/* implementation */",selected))],Audit.Platform,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)).Emit(ms);
        if(!result.Success)throw new Exception(string.Join("\n",result.Diagnostics));
        Assembly.Load(ms.ToArray()).GetType("RunnerProbe")!.GetMethod("Verify")!.Invoke(null,null);
    }
}
