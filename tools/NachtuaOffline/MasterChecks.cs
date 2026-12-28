using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Reflection;
static class MasterChecks
{
    public static void Run(string root)
    {
        var dir=Path.Combine(root,"NachtsUltras-ClassData/working/Nachtborn");
        var code=File.ReadAllText(Path.Combine(dir,"00NachtbornMaster.cs"));
        var tree=CSharpSyntaxTree.ParseText(code).GetRoot();
        var session=CSharpSyntaxTree.ParseText(File.ReadAllText(Path.Combine(dir,"NachtbornSession.cs"))).GetRoot();
        var route=tree.DescendantNodes().OfType<ClassDeclarationSyntax>().Single(c=>c.Identifier.Text=="NachtbornRoute");
        var season=CSharpSyntaxTree.ParseText(File.ReadAllText(Path.Combine(dir,"Other/Classes/NoClassClasses/NoHollowbornClass.cs"))).GetRoot()
            .DescendantNodes().OfType<MethodDeclarationSyntax>().Single(m=>m.Identifier.Text=="InSeason");
        foreach(var f in Directory.GetFiles(dir,"*Merge.cs",SearchOption.AllDirectories))
            if(!code.Contains("new Nacht"+Path.GetFileNameWithoutExtension(f)+"(")) throw new Exception("Missing shop: "+f);
        if(code.Contains(".ScriptMain(") || code.Contains("10001)") || !code.Contains("Progress(true)") ||
           !code.Contains("NachtCoreHollowbornStory") || !code.Contains("NachtCoreHollowbornLichKing") ||
           !code.Contains("NachtCoreHollowbornChaosEnvoy") || !code.Contains("NachtCoreHollowbornPaladin") ||
           !code.Contains("NachtCoreHollowbornDoomKnight"))throw new Exception("Incomplete or nested master.");
        var army=CSharpSyntaxTree.ParseText(File.ReadAllText(Path.Combine(dir,"../Army/ArmyCoordinator.cs"))).GetRoot();
        var fatal=army.DescendantNodes().OfType<ClassDeclarationSyntax>().Single(c=>c.Identifier.Text=="ArmySessionException");
        string test="using System;using System.Linq;using System.Collections.Generic;"+fatal+session.DescendantNodes().OfType<ClassDeclarationSyntax>().Single(c=>c.Identifier.Text=="NachtbornHold")+route+"""
        public static class Exercise
        {
        """+season+"""
            public static void Run()
            {
                if(InSeason(new DateTime(2026,3,31,23,59,59)) || !InSeason(new DateTime(2026,4,1))
                   || !InSeason(new DateTime(2026,7,27,11,59,59)) || InSeason(new DateTime(2026,7,27,12,0,0))
                   || InSeason(new DateTime(2026,12,15)))throw new Exception("Armor date window");
                var recovery=new NachtbornRoute();
                int ran=0;
                recovery.Add("Archfiend",()=>ran+=100);
                recovery.Add("No Hollowborn Class",()=>ran+=100,()=>false,()=>"out of season");
                recovery.Add("Next",()=>ran++,()=>ran==1);
                var old=new[]{new NachtbornRoute.Step{Name="Archfiend",State="Failed",Detail="badge"},
                    new NachtbornRoute.Step{Name="No Hollowborn Class",State="Stopped"},new NachtbornRoute.Step{Name="Next"}};
                if(recovery.ResumeSeasonal(old.Reverse().ToArray())!=0)throw new Exception("Invalid route accepted");
                int start=recovery.ResumeSeasonal(old);
                recovery.Run(()=>false,label=>{},()=>{},()=>{},start);
                if(start!=1 || ran!=1 || recovery.Steps[0].Detail!="badge" || recovery.Steps[1].State!="Deferred"
                    || recovery.Steps[2].State!="Verified")throw new Exception("Seasonal checkpoint");
                Console.WriteLine("Seasonal dates, checkpoint validation, deferral and continuation passed.");
                var blocked=new NachtbornRoute();
                int attempted=0,cleaned=0;
                blocked.Add("archfiend",()=>{attempted++;throw new ArmySessionException("queue error");});
                for(int j=1;j<64;j++)blocked.Add("later",()=>attempted++);
                bool stopped=false;
                try{blocked.Run(()=>false,name=>{},()=>cleaned++,()=>{});}
                catch(ArmySessionException){stopped=true;}
                if(!stopped || attempted!=1 || cleaned!=1 || blocked.Steps[0].State!="Blocked" ||
                    blocked.Steps.Skip(1).Any(s=>s.State!="Queued"))throw new Exception("Queue failure cascaded through master");
                Console.WriteLine("Persistent queue failure blocks one objective and leaves the other 63 queued.");
                for(int i=0;i<16;i++)
                {
                    var route=new NachtbornRoute();
                    int work=0;bool stop=false;
                    route.Add("owned",()=>work+=100,()=>true);
                    route.Add("weekly",()=>work+=100,()=>false,()=>"locked");
                    route.Add("broken",()=>throw new InvalidOperationException("missing"));
                    route.Add("normal",()=>work++,()=>work>0);
                    route.Add("unverified",()=>work++,()=>false);
                    route.Add("stop",()=>stop=true);
                    route.Add("later",()=>work+=100);
                    route.Run(()=>stop,name=>{},()=>{},()=>{});
                    if(work!=2 || route.Steps[0].State!="Owned" || route.Steps[1].State!="Deferred" ||
                       route.Steps[2].State!="Failed" || route.Steps[3].State!="Verified" ||
                       route.Steps[4].State!="Pending" || route.Steps[5].State!="Stopped" ||
                       route.Steps[6].State!="Queued")throw new Exception("Master routing regression");
                }
            }
        }
        """;
        using var ms=new MemoryStream();
        var emit=CSharpCompilation.Create("Master_"+Guid.NewGuid().ToString("N"),[CSharpSyntaxTree.ParseText(test)],Audit.Platform,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)).Emit(ms);
        if(!emit.Success)throw new Exception(string.Join("\n",emit.Diagnostics));
        Assembly.Load(ms.ToArray()).GetType("Exercise")!.GetMethod("Run")!.Invoke(null,null);
        Console.WriteLine("Master: 16 route tests, all merge shops, already owned, weekly lock, error isolation, cancellation.");
    }
}
