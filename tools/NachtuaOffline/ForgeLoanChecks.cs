using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System.Reflection;

static class ForgeLoanChecks
{
    public static void Run(string root)
    {
        string src=File.ReadAllText(Path.Combine(root,"NachtsUltras-ClassData/working/Army/ForgeArmyNacht.cs"));
        int start=src.IndexOf("    private bool LendToJoe()",StringComparison.Ordinal);
        string loan=src[start..src.IndexOf("    private void WaitForDailies",start,StringComparison.Ordinal)];
        const string fixture="""
        using System;
        using System.Collections.Generic;
        using System.Linq;
        public class Probe
        {
            class OptionContainer {
                public Dictionary<string,Probe[]> MultipleOptions=new(){{"Setup",new[]{new Probe(true)}}};
                public Dictionary<Probe,string> OptionValues=new();
            }
            Probe(bool dummy){}
            Probe(){Config=new OptionContainer();Config.OptionValues[Config.MultipleOptions["Setup"][0]]="9001";}
            Probe Bot=>this; Probe Player=>this; Probe Map=>this; Probe CurrentClass=>this;
            Probe Core=>this; Probe DailyHost=>this; Probe queue=>this; Probe CoreFarms=>this;
            Probe ForgeArmyPolicy=>this; Probe NachtuaJoeCycle=>this; Probe NachtTower=>this;
            OptionContainer Config;
            Probe Snapshot()=>this;
            Probe[] People=>new[]{new Probe(true){Name=me,State=State}};
            bool Same(string a,string b)=>a==b;
            bool SamePlayer()=>true;
            bool NeedsCarrier(string r,string s,int n)=>true;
            string Name="PrivateRoomNumber",Cell="r3",Pad="Left",me="test",State="FARMING",Task="Forge";
            bool Early=true,helpJoe=true,loaned,disposed,preparing,farmingGold,ShouldExit,Alive=true,InCombat,HasTarget;
            int room=8008,RoomNumber=8008,kitGear;long nextJoeCheck;
            object sync=new(),ForgeGold=new(),kit;
            string partyName="",joeRoot="",server="",kitClass="",mode="",role="",location="";
            int Floor(string m)=>0;
            void Check(){if(ShouldExit)throw new OperationCanceledException();}
            void Set(string state,string task,bool early){State=state;Task=task;Early=early;}
            void Log(string text){}
            void Report(string text){}
            void StopEngine(){}
            void UseRole(string name){role=name;}
            void TravelTower(int n,string c,string p)=>throw new Exception();
            void Join(string name,string cell,string pad){location=name+cell+pad;}
            void PrepareKit(string name,bool restore){if(role!=name)throw new Exception();}
            void RunManagerCycle(bool carrier,Action start){
                if(!carrier||!loaned||State!="JOE"||ForgeGold!=null||Config.OptionValues.Values.Single()!="8008")throw new Exception("Bad loan");
                if(mode=="busy")throw new Exception("Busy account lent");
                if(mode=="unmatched")return;
                start();Name="Ultra";Cell="Enter";
                if(mode=="stop")ShouldExit=true;
                if(mode=="error")throw new ApplicationException();
            }
            /* loan */
            public static void Test(){
                foreach(string mode in new[]{"normal","error","stop","busy","unmatched"}){
                    var p=new Probe{mode=mode,InCombat=mode=="busy",Name="farm"};
                    try{if(p.LendToJoe()!=(mode=="normal"))throw new Exception("Unexpected loan");}
                    catch(ApplicationException) when(mode=="error"){}
                    catch(OperationCanceledException) when(mode=="stop"){}
                    if(p.loaned||p.ForgeGold==null||p.Config.OptionValues.Values.Single()!="9001")throw new Exception("Hooks leaked");
                    if(mode!="stop" && (p.State!="FARMING"||p.Task!="Forge"||!p.Early))throw new Exception("Lost farm");
                    if(mode is "normal" or "error"){
                        if(p.role!="farm" || p.location!="farmr3Left")throw new Exception("Lost class or cell");
                    }else if(p.location!=""||p.role!="")throw new Exception("Unexpected movement");
                }
                Console.WriteLine("Forge loan passed. Restore, unmatched, busy, exception and manual stop.");
            }
        }
        """;
        using var stream=new MemoryStream();
        var result=CSharpCompilation.Create("ForgeLoan_"+Guid.NewGuid().ToString("N"),
            [CSharpSyntaxTree.ParseText(fixture.Replace("/* loan */",loan))],Audit.Platform,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)).Emit(stream);
        if(!result.Success)throw new Exception(string.Join("\n",result.Diagnostics));
        Assembly.Load(stream.ToArray()).GetType("Probe")!.GetMethod("Test")!.Invoke(null,null);
    }
}
