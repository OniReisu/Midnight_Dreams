using Link = NachtuaJoeCycle;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System.Reflection;

static class JoeCycleChecks
{
    public static void RunClients(string workspace)
    {
        string source=File.ReadAllText(Path.Combine(workspace,"deliverables/OptimizedJoe/Scripts/NachtsUltras/0AllUltrasNacht.cs"));
        int start=source.IndexOf("    private static readonly string[] CycleBosses",StringComparison.Ordinal);
        int end=source.IndexOf("    public bool HasAnyDailyUltraEnabledForFarmerJoe",start,StringComparison.Ordinal);
        string code=source[start..end];
        string fixture="""
        using System;
        using System.IO;
        using System.Linq;
        using System.Collections.Generic;
        using System.Threading;
        using System.Threading.Tasks;
        using System.Diagnostics;
        public sealed class TestClient
        {
            [ThreadStatic] static TestClient now;
            static string directory;
            static class ClientFileSources { public static string SkuaOptionsDIR=>directory; }
            public string Name;
            TestClient Bot=>this; TestClient Core=>this; TestClient Config=>this; TestClient Quests=>this;
            TestClient Player=>this; TestClient Nachtua=>this; TestClient Skills=>this; TestClient Options=>this;
            TestClient Inventory=>this;
            TestClient[] Items=>new[]{this};
            enum ItemCategory {Class}
            ItemCategory Category=>ItemCategory.Class;
            public int Level=80;
            string ServerIP=>"one";bool LoggedIn=>true;
            string Username()=>Name;
            bool InfiniteRange=false,dailyOnlyFromFarmerJoe;
            string[] carryTeam,carriedSet;
            static bool exit;
            string LogPrefix=>"test";
            void Logger(string s,string p){}
            void Sleep(int ms)=>Thread.Sleep(Math.Min(ms,8));
            bool IdleWaitShouldExit()=>Volatile.Read(ref exit);
            T Get<T>(string group,string key)=>(T)(object)8008;
            bool HasBeenCompleted(int quest)=>true;
            bool IsDailyComplete(int quest)=>quest==8153 && credited;
            string GetCompositionName(string boss)=>"Auto";
            int BuildSelectedMask()=>2;
            int BuildLocalRequiredMask()=>credited ? 0 : 2;
            void Stop(){}
            const int EzrajalBit=1,WardenBit=2,EngineerBit=4,TyndariusBit=8;
            static int[] UltraBits={1,2,4,8};
            static class CarryRunner {
                public static bool SoloTauntEnabled()=>false;
                public static void SetCycleClasses(Dictionary<string,string[]> current) {
                    if(current!=null && !current.ContainsKey("New"))throw new Exception("Wrong inventory");
                }
            }
            static class NachtuaUltraCore {
                [ThreadStatic] public static string[] RosterOverride,CarriedAccounts,LineupOverride;
                [ThreadStatic] public static int SoloTaunterSlot;
                [ThreadStatic] public static object SoloSlotProvider;
            }
            bool ArrangeRosterFor(string boss,string category){
                if(boss!="UltraWarden"||carriedSet.Single()!="New")throw new Exception("Wrong assignment");
                NachtuaUltraCore.RosterOverride=carryTeam;
                return true;
            }
            bool credited;
            static int fought,loans,returned;
            enum UltraRunResult {Completed,Failed}
            class UltraEzrajalNacht { public UltraRunResult RunFromMaster()=>throw new Exception("Unexpected boss"); }
            class UltraEngineerNacht : UltraEzrajalNacht {}
            class UltraTyndariusNacht : UltraEzrajalNacht {}
            class UltraWardenNacht {
                public UltraRunResult RunFromMaster(){
                    if(NachtuaUltraCore.RosterOverride.Length!=4)throw new Exception("Missing roster");
                    Interlocked.Increment(ref fought);
                    now.credited=true;return UltraRunResult.Completed;
                }
            }
            /* method */
            public static void Test(string path)
            {
                directory=path;
                using var driver=new NachtuaJoeCycle.Manager(Path.Combine(path,"Army","JoeCycle"));
                driver.Tick();
                var players=new[]{"A","B","C","New"}.Select(name=>Task.Factory.StartNew(()=>{
                    now=new TestClient{Name=name,credited=name!="New"};
                    if(name=="New")now.RunManagerCycle(false);
                    else {
                        now.RunManagerCycle(true,()=>Interlocked.Increment(ref loans));
                        Interlocked.Increment(ref returned);
                    }
                    if(now.InfiniteRange||now.dailyOnlyFromFarmerJoe||NachtuaUltraCore.RosterOverride!=null||
                       NachtuaUltraCore.CarriedAccounts!=null)throw new Exception("Overrides leaked");
                },TaskCreationOptions.LongRunning)).ToArray();
                try{
                    var clock=Stopwatch.StartNew();
                    while((driver.Clears==0 || Volatile.Read(ref returned)!=3) && clock.Elapsed.TotalSeconds<8 && !players.Any(p=>p.IsFaulted)){
                        driver.Tick();Thread.Sleep(10);
                    }
                }finally{Volatile.Write(ref exit,true);if(!Task.WaitAll(players,3000))throw new Exception("Stuck clients");}
                if(driver.Clears!=1 || fought!=4 || loans!=3 || returned!=3)throw new Exception("Expected three Forge loans, four Warden calls and one recruit credit");
                Console.WriteLine("Four simulated clients passed. Warden, credit and clean return.");
            }
        }
        """;
        using var stream=new MemoryStream();
        var result=CSharpCompilation.Create("Cycle_"+Guid.NewGuid().ToString("N"),
            [CSharpSyntaxTree.ParseText(fixture.Replace("/* method */",code))],
            Audit.Platform.Append(MetadataReference.CreateFromFile(typeof(Link).Assembly.Location)),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)).Emit(stream);
        if(!result.Success)throw new Exception(string.Join("\n",result.Diagnostics));
        var test=Assembly.Load(stream.ToArray()).GetType("TestClient")!.GetMethod("Test")!;
        var dir=Directory.CreateTempSubdirectory("JoeFour-");
        try {test.Invoke(null,[dir.FullName]);} finally {dir.Delete(true);}
    }
    public static void Run()
    {
        string root=Path.Combine(Path.GetTempPath(),"JoeTests-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            void Check(bool ok,string message){if(!ok)throw new Exception(message);}
            Link.Seat? Seat(string id,bool helper=true,int room=8008,string server="one",int mask=1)
                =>Link.Join(root,id,server,room,helper,mask,new[]{"Auto","Auto","Auto","Auto"},new[]{"Class "+id});
            Check(Seat("test")==null,"Cycle off");
            using var driver=new Link.Manager(root);
            driver.Tick();
            Check(!Link.NeedsCarrier(root,"one",8008),"No recruit should interrupt farming");
            using var joe=Seat("Recruit",false)!;
            Check(Link.NeedsCarrier(root,"one",8008) && !Link.NeedsCarrier(root,"two",8008)
                && !Link.NeedsCarrier(root,"one",8009),"Wrong Forge request scope");
            using var a=Seat("A")!;
            using var b=Seat("B")!;
            using var wrong=Seat("W",true,8111)!;
            using var far=Seat("F",true,8008,"two")!;
            using var other=Seat("G",true,8008,"one",2)!;
            driver.Tick();
            Check(joe.Poll()==null,"Mismatched party");
            using var c=Seat("C")!;
            driver.Tick();
            var match=joe.Poll()!;
            Check(!Link.NeedsCarrier(root,"one",8008),"Already assigned team interrupted more farmers");
            Check(match.Team.Length==4 && match.Team.Last()=="Recruit" && match.Bit==1,"Unexpected match");
            Check(match.Inventory[3].Single()=="Class Recruit","Recruit's current class missing");
            foreach(var seat in new[]{a,b,c})seat.Ready(match,"same");
            driver.Tick();
            Check(!joe.Poll()!.Go,"Missing fourth confirmation");
            joe.Ready(match,"different");
            driver.Tick();
            Check(joe.Poll()==null && driver.Clears==0,"Mismatched plans");
            using var next=Seat("Next",false)!;
            driver.Tick();
            var m=next.Poll()!;
            foreach(var seat in new[]{a,b,c,next})seat.Ready(m,"agreed");
            driver.Tick();
            Check(next.Poll()!.Go,"No release");
            next.Finish(m,true);
            driver.Tick();
            Check(driver.Clears==0,"Early release");
            foreach(var seat in new[]{a,b,c})seat.Finish(m,false);
            driver.Tick();
            Check(driver.Clears==1,"Credit missing");
            next.Dispose();
            using var third=Seat("Third",false)!;
            driver.Tick();
            var t=third.Poll()!;
            foreach(var seat in new[]{a,b,c,third})seat.Ready(t,"agreed");
            driver.Tick();
            foreach(var seat in new[]{a,b,c,third})seat.Finish(t,false);
            driver.Tick();
            Check(driver.Clears==1,"Wipe marked clear");
            using var stopped=Seat("Stopped",false)!;
            driver.Tick();
            Check(stopped.Poll()!=null,"No proposal");
            c.Dispose();
            driver.Tick();
            Check(stopped.Poll()==null,"Stopped seat retained");
            driver.Dispose();
            Check(!a.Active,"Stopped manager still active");
            using var second=new Link.Manager(root);
            second.Tick();
            Check(!a.Active && second.Waiting==0,"Old session reused");
            Console.WriteLine("Native Joe cycle passed. Matching, readiness, withdrawal, credit, wipe, rotation and restart.");
        }
        finally { Directory.Delete(root,true); }
    }
}
