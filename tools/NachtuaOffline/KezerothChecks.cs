using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Reflection;
using System.Text.Json;

static class KezerothChecks
{
    internal static void Run(string root,string ownership)
    {
        var path=Path.Combine(root,"NachtsUltras-ClassData/working/NachtsUltras");
        var src=File.ReadAllText(Path.Combine(path,"Extras/SevenPlayerUltras/KezerothNacht.cs"));
        var cls=CSharpSyntaxTree.ParseText(src).GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>()
            .Single(c=>c.Identifier.Text=="KezerothPlan");
        var planner=CSharpSyntaxTree.ParseText(File.ReadAllText(Path.Combine(path,"UltraCompositions.cs"))).GetRoot();
        string Pure(string name)=>planner.DescendantNodes().OfType<MethodDeclarationSyntax>().Single(m=>m.Identifier.Text==name).ToString();
        var plan=planner.DescendantNodes().OfType<ClassDeclarationSyntax>().Single(c=>c.Identifier.Text=="PlanResult");
        var code="using System;using System.Linq;using System.Collections.Generic;using System.IO;public static class UltraCompositions {"+
            plan+Pure("Permutations")+Pure("AssignOwnedRoles")+Pure("IsTimeEmperor")+Pure("IsEmperorOwner")+"}" +cls+"""
            public static class Test {
                public static void Check(Dictionary<string,string[]> owned) {
                    void Assert(bool b,string msg){if(!b)throw new Exception(msg);}
                    var ci=StringComparer.OrdinalIgnoreCase;
                    var team=KezerothPlan.DefaultTeam.Split(',');
                    var p=KezerothPlan.Build(team,owned,"Speed");
                    Assert(p.Ok,string.Join(" ",p.Notes));
                    Assert(p.Classes.SequenceEqual(new[]{"Verus DoomKnight","Legion Revenant","Lord of Order","Guardian","Time Emperor","Archivist of Temporis"},ci),"Unexpected default classes");
                    Assert(ci.Equals(p.Roster[3],"Example01") && ci.Equals(p.Roster[4],"Example05") && ci.Equals(p.Roster[5],"Example06"),"Owners");
                    Console.WriteLine("Kezeroth: "+string.Join(", ",p.Roster.Zip(p.Classes,(u,c)=>u+"="+c)));
                    foreach(string mode in new[]{"Speed","Guide","Auto","Emperor","Archivist","Farmable"})
                    {
                        var v=KezerothPlan.Build(team,owned,mode);
                        Assert(v.Ok,mode+" "+string.Join(" ",v.Notes));
                        Assert(v.Classes.Take(2).SequenceEqual(new[]{"Verus DoomKnight","Legion Revenant"},ci),mode+" Freeze");
                        Assert(v.Classes.All(x=>!x.Contains("Chrono",StringComparison.OrdinalIgnoreCase)),mode+" chrono");
                        Assert(v.Roster.Distinct(ci).Count()==6,"Repeated character");
                        if(mode=="Guide")Assert(v.Classes.Contains("Guardian") && v.Classes.Contains("ArchPaladin") && v.Classes.Contains("StoneCrusher"),"guide");
                        Assert(v.Roster.SequenceEqual(KezerothPlan.Build(team.Reverse().ToArray(),owned,mode).Roster,ci),"Slot dependency");
                    }
                    string[] missing=team.Select(x=>ci.Equals(x,"Example05")?"Example08":x).ToArray();
                    var replaced=new Dictionary<string,string[]>(owned,ci);
                    replaced["Example08"]=owned["Example08"].Concat(new[]{"Time Emperor","Chrono ShadowSlayer","Chrono Commandant"}).ToArray();
                    Assert(!KezerothPlan.Build(missing,replaced,"Speed").Ok,"Invalid TE owner");
                    Assert(!KezerothPlan.Build(team.Take(5).ToArray(),owned,"Speed").Ok,"Short group");
                    Assert(!KezerothPlan.Build(team.Take(5).Append(team[0]).ToArray(),owned,"Auto").Ok,"Duplicate");
                    Assert(KezerothPlan.Guest(team,team,"")=="","Missing guest");
                    var all=team.Append("Guest A").ToArray();
                    Assert(KezerothPlan.Guest(team,all,"guest a")=="Guest A","Named guest");
                    Assert(KezerothPlan.Guest(team,all,"")=="Guest A","Autodetect");
                    Assert(KezerothPlan.Guest(team,all,"Other")=="","Wrong guest");
                    Assert(KezerothPlan.Guest(team,team.Skip(1).Append("Guest A").Append("Guest B"),"Guest A")=="","Missing bot");
                    var f=new KezerothPlan.Freeze();
                    Assert(f.Due(13000,false)==-1 && f.Due(14000,false)==0 && f.Due(15000,true)==-1,"Opening fallback");
                    Assert(f.Due(28000,true)==1 && f.Due(28050,true)==-1 && f.Due(43000,false)==0,"Alternate and debounce");
                    Console.WriteLine("Kezeroth passed: all six lineups, strict ownership, guest selection, Freeze alternation and fallback.");
                }
            }
            """; 
        using var ms=new MemoryStream();
        var emit=CSharpCompilation.Create("Kezeroth_"+Guid.NewGuid().ToString("N"),[CSharpSyntaxTree.ParseText(code)],Audit.Platform,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)).Emit(ms);
        if(!emit.Success) throw new Exception(string.Join("\n",emit.Diagnostics));
        using var scans=JsonDocument.Parse(File.ReadAllBytes(ownership));
        var owned=scans.RootElement.EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value.GetProperty("Classes").EnumerateArray()
            .Select(c=>c.GetProperty("Name").GetString()!).ToArray(),StringComparer.OrdinalIgnoreCase);
        Assembly.Load(ms.ToArray()).GetType("Test")!.GetMethod("Check")!.Invoke(null,[owned]);
    }
}
