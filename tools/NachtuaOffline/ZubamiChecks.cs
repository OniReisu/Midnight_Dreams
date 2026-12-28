using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Reflection;
using System.Text.Json;

static class ZubamiChecks
{
    internal static void Run(string root,string ownership)
    {
        var path=Path.Combine(root,"NachtsUltras-ClassData/working/NachtsUltras");
        var src=File.ReadAllText(Path.Combine(path,"../Nachtborn/BlightedZubamiNacht.cs"));
        var cls=CSharpSyntaxTree.ParseText(src).GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>()
            .Single(c=>c.Identifier.Text=="ZubamiPlan");
        var gramiel=CSharpSyntaxTree.ParseText(File.ReadAllText(Path.Combine(path,"../Nachtborn/NachtbornGramiel.cs"))).GetRoot()
            .DescendantNodes().OfType<ClassDeclarationSyntax>().Single(c=>c.Identifier.Text=="NachtbornGramielPlan");
        var checkGoals=CSharpSyntaxTree.ParseText(src).GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Single(m=>m.Identifier.Text=="CheckGoals").ToString();
        var planner=CSharpSyntaxTree.ParseText(File.ReadAllText(Path.Combine(path,"UltraCompositions.cs"))).GetRoot();
        string Pure(string name)=>planner.DescendantNodes().OfType<MethodDeclarationSyntax>().Single(m=>m.Identifier.Text==name).ToString();
        var plan=planner.DescendantNodes().OfType<ClassDeclarationSyntax>().Single(c=>c.Identifier.Text=="PlanResult");
        var code="using System;using System.Linq;using System.Collections.Generic;using System.IO;public static class UltraCompositions {"+
            plan+Pure("Permutations")+Pure("AssignOwnedRoles")+Pure("IsTimeEmperor")+Pure("IsEmperorOwner")+"}"+cls+gramiel+"""
            public class BadgeTest {
                public int Count,goal=2,pickups; public bool collecting,ShouldExit=false,allow=true;
                int[] collectors={1,4}; string Badge="Blighted Zubami Badge";
                public HashSet<(int,string)> sent=new();
                public BadgeTest Bot=>this; public BadgeTest Drops=>this; public BadgeTest nacht=>this;
                public bool Signal(string tag)=>sent.Add((1,tag));
                public bool Seen(string tag,int slot)=>sent.Contains((slot,tag));
                public void Pickup(string item){if(item!=Badge) throw new Exception(); pickups++;}
                public void Sleep(int ms){} public void Log(string msg){}
                public bool Gate(string step,bool ok)=>ok && allow;
                public bool Finished(int pull)=>CheckGoals(pull,out bool done) && done;
            """+checkGoals+"""
            }
            public static class Test {
              public static void Check(Dictionary<string,string[]> owned) {
                void Assert(bool b,string msg){if(!b) throw new Exception(msg);}
                var accounts="Example01,Example02,Example03,Example04,Example05,Example06,Example07,Example08,Example09,Example10,Example11,Example12,Example13,Example14,Example15,Example16".Split(',');
                foreach(var wave in accounts.Skip(5).Chunk(2).Select(pair=>accounts.Take(5).Concat(pair).ToArray()))
                {
                    var p=ZubamiPlan.Build(wave,owned,"Emperor");
                    Assert(p.Ok && p.Roster[Array.IndexOf(p.Classes,"Time Emperor")].Equals("Example05",StringComparison.OrdinalIgnoreCase),"Wave lacks TE or ownership coverage: "+string.Join(", ",wave));
                    Console.WriteLine("HBA: "+string.Join(", ",p.Roster.Zip(p.Classes,(u,c)=>u+"="+c)));
                }
                foreach(var guest in accounts.Skip(3))
                {
                    var team=accounts.Take(3).Append(guest).ToArray();
                    var plan=NachtbornGramielPlan.Build(team,owned);
                    Assert(plan.Ok && plan.Roster[0]=="Example01" && plan.Classes[0]=="Guardian" && plan.Roster.Skip(1).Contains(guest),"Gramiel roles: "+guest);
                }
                Console.WriteLine("Gramiel: all 13 fourth seats match actual class ownership.");
                int combinations=0;
                foreach(var a in accounts.Skip(4))
                foreach(var b in accounts.Skip(4).Where(x=>x!=a).Append(""))
                foreach(var te in new[]{true,false})
                {
                    var team=accounts.Take(4).Concat(te?accounts.Skip(4).Take(1):Array.Empty<string>()).Concat(new[]{a,b}).Where(x=>x!="").Distinct().ToArray();
                    var z=ZubamiPlan.Build(team,owned,team.Contains("Example05")?"Emperor":"Auto");
                    var v=ZubamiPlan.VoidPlan(team,owned);
                    Assert(z.Ok,"Zubami: "+string.Join(",",team));
                    if(team.Contains("Example05"))
                    {
                        var adaptive=ZubamiPlan.Build(team.Reverse().ToArray(),owned,"Adaptive");
                        Assert(adaptive.Ok && adaptive.Classes[Array.IndexOf(adaptive.Roster,"Example01")]=="Guardian","Lost Guardian "+string.Join(",",team));
                        string support=adaptive.Classes[Array.IndexOf(adaptive.Roster,"Example05")];
                        Assert(team.Length==5 ? support=="Obsidian Paladin Chronomancer" : support=="Time Emperor","Wrong support in "+team.Length);
                        Assert(adaptive.Classes.Contains("Lord of Order") && adaptive.Classes.Contains("Legion Revenant") && adaptive.Classes.Contains("ArchPaladin"),"Missing support");
                    }
                    Assert(v.Ok && v.Classes[0]=="Legion Revenant" && v.Roster.Length==team.Length,"Void: "+string.Join(",",team));
                    combinations++;
                }
                Console.WriteLine($"Army: {combinations} roster permutations verified for all three encounters.");
                var check=new BadgeTest { Count=2 };
                Assert(!check.Finished(1) && check.sent.Count==0,"Helper should not count");
                check.collecting=true;
                Assert(!check.Finished(1),"One collector still needs badges");
                check.sent.Add((4,"BADGE_2")); check.Count=1;
                Assert(!check.Finished(2) && check.pickups==12,"Missed drop or stale signal");
                check.Count=2; check.sent.Add((4,"BADGE_3"));
                Assert(check.Finished(3),"Should finish when all have two badges");
                check.allow=false;
                Assert(!check.Finished(4),"Failed sync treated as success");
                foreach(var n in new[]{5,6,7}) {
                  var team=ZubamiPlan.DefaultTeam.Split(',').Select(a=>a.Trim()).Take(n).ToArray();
                  foreach(var mode in new[]{"Auto","Sustain","Farmable","Emperor"}) {
                    var plan=ZubamiPlan.Build(team,owned,mode);
                    Assert(plan.Ok && plan.Roster.Distinct().Count()==n, mode+" "+n+": "+string.Join(",",plan.Notes));
                    var rev=ZubamiPlan.Build(team.Reverse().ToArray(),owned,mode);
                    if(mode=="Auto" || mode=="Emperor")
                        Assert(plan.Classes[Array.IndexOf(plan.Roster,"Example01")]=="Guardian","Example01 lost DPS in "+n);
                    Assert(plan.Roster.SequenceEqual(rev.Roster),"Order dependence");
                    for(int i=0;i<n;i++) {
                      string c=plan.Classes[i], user=plan.Roster[i];
                      Assert(c!="Oracle" && (UltraCompositions.IsTimeEmperor(c) ? UltraCompositions.IsEmperorOwner(user) : owned[user].Contains(c)), "Incorrect owner");
                    }
                    Assert(plan.Classes.Any(UltraCompositions.IsTimeEmperor)==(mode=="Auto"||mode=="Emperor"),"Wrong TE mode");
                  }
                  team[4]="Example12";
                  Assert(!ZubamiPlan.Build(team,owned,"Emperor").Ok,"Missing TE owner accepted");
                  Assert(ZubamiPlan.Build(team,owned,"Auto").Ok,"Missing fallback");
                  team[4]=team[0];
                  Assert(!ZubamiPlan.Build(team,owned,"Auto").Ok,"Duplicate accepted");
                }
                Assert(ZubamiPlan.Next(0,0,0,true)==1 && ZubamiPlan.Next(1,1,0,true)==2 && ZubamiPlan.Next(2,2,0,true)==3,"2 3 4 opener");
                Assert(ZubamiPlan.Next(0,0,3000,true)==0 && ZubamiPlan.Next(0,0,250,true)==4,"Replay timing");
                Assert(ZubamiPlan.Next(0,0,250,false)==0 && ZubamiPlan.Next(0,0,0,false)==1,"No replay fallback");
                Assert(ZubamiPlan.Next(0,2,0,false)==3,"Recover stacks");
              }
            }
            """;
        using var ms=new MemoryStream();
        var emit=CSharpCompilation.Create("Zubami_"+Guid.NewGuid().ToString("N"),[CSharpSyntaxTree.ParseText(code)],Audit.Platform,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)).Emit(ms);
        if(!emit.Success) throw new Exception(string.Join("\n",emit.Diagnostics));
        using var scans=JsonDocument.Parse(File.ReadAllBytes(ownership));
        var owned=scans.RootElement.EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value.GetProperty("Classes").EnumerateArray()
            .Select(c=>c.GetProperty("Name").GetString()!).ToArray(),StringComparer.OrdinalIgnoreCase);
        Assembly.Load(ms.ToArray()).GetType("Test")!.GetMethod("Check")!.Invoke(null,[owned]);
        Console.WriteLine("Zubami passed: 5/6/7, four modes, ownership, reordering, TE fallback, defensive sequence and badge completion.");
    }
}
