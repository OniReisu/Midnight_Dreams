using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Reflection;
using System.Text.Json;

static class FriendTrialChecks
{
    internal static void Run(string root,string ownership)
    {
        var path=Path.Combine(root,"NachtsUltras");
        var src=File.ReadAllText(Path.Combine(path,"0CarryFriendNacht.cs"));
        var cls=CSharpSyntaxTree.ParseText(src).GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>()
            .Single(c=>c.Identifier.Text=="FriendTrial");
        var planner=CSharpSyntaxTree.ParseText(File.ReadAllText(Path.Combine(path,"UltraCompositions.cs"))).GetRoot();
        string Pure(string name)=>planner.DescendantNodes().OfType<MethodDeclarationSyntax>().Single(m=>m.Identifier.Text==name).ToString();
        var plan=planner.DescendantNodes().OfType<ClassDeclarationSyntax>().Single(c=>c.Identifier.Text=="PlanResult");
        var code="using System;using System.Linq;using System.Collections.Generic;using System.IO;public static class UltraCompositions {"+
            plan+Pure("Permutations")+Pure("AssignOwnedRoles")+Pure("IsTimeEmperor")+Pure("IsEmperorOwner")+"}" +cls+"""
            public static class Test {
                public static void Check(Dictionary<string,string[]> owned) {
                    void Assert(bool b,string msg){if(!b)throw new Exception(msg);}
                    var ci=StringComparer.OrdinalIgnoreCase;
                    var timer=new FriendTrial.FocusClock();
                    Assert(timer.Next(0,true,true)==5,"Scroll opener");
                    timer.Cast(5,0);
                    timer.Observe(250,0.1);
                    timer.Observe(1200,0);
                    Assert(timer.Next(5400,true,true)==0 && timer.Next(5450,true,true)==3,"Missing or stale Focus fallback");
                    timer.Cast(3,5500);
                    Assert(timer.Next(8949,true,true)==0 && timer.Next(8950,true,true)==5,"Flux duration");
                    timer.Cast(5,10000);
                    timer.Observe(10400,3.6);
                    timer.Observe(11500,6);
                    Assert(timer.Next(13499,true,true)==0 && timer.Next(13500,true,true)==3,"Short Focus expiry");
                    Assert(timer.Next(13500,false,false)==0 && timer.Next(13900,false,true)==3,"Cooldown retry");
                    Assert(!FriendTrial.NeedsHeal(0,5000) && !FriendTrial.NeedsHeal(4000,5000),"No wasted Hymn");
                    Assert(FriendTrial.NeedsHeal(1,0) && FriendTrial.NeedsHeal(1300,5000),"Shockwave emergency");
                    Assert(FriendTrial.SupportSkill(false,true,true,true)==3,"Open with Seal");
                    Assert(FriendTrial.SupportSkill(true,true,true,true)==2,"Hymn priority");
                    Assert(FriendTrial.SupportSkill(true,false,false,true)==1,"Build Commandment while heal on cooldown");
                    Assert(FriendTrial.SupportSkill(false,true,false,false)==0,"No Eden or idle heal");
                    Console.WriteLine("Warden rotation checks passed.");
                    var solo=new FriendTrial.Contracts();
                    Assert(solo.Pick(4599,0,false,true,true)==0,"Early opening");
                    Assert(solo.Pick(4600,0,false,true,true)==5,"Opening Enrage");
                    solo.MarkCast();
                    Assert(solo.Pick(5000,0,false,true,true)==0,"Duplicate cast");
                    solo.Abyss(9900);
                    Assert(solo.Due==11900 && solo.Pick(11900,0,false,true,true)==3,"Solo Flux after cue");
                    Assert(solo.Pick(11900,2,false,true,true)==0,"AP incorrectly takes solo");
                    Assert(solo.Pick(11900,0,false,true,false)==5,"Solo readiness fallback");
                    solo.MarkCast();
                    Assert(solo.Pick(18600,0,false,true,true)==5,"Third solo");
                    var pair=new FriendTrial.Contracts();
                    for(int j=1;j<=12;j++){
                        long time=j*7000-2400;
                        int owner=j%2==1?0:2;
                        Assert(pair.Pick(time,owner,true,true,true)==5 && pair.Pick(time,2-owner,true,true,true)==0,"Pair ownership");
                        Assert(pair.Pick(time,3,true,true,true)==0,"Pilot taunt");
                        if(owner==2)Assert(pair.Pick(time,owner,true,false,true)==0,"AP must never use Flux");
                        pair.MarkCast();
                    }
                    var late=new FriendTrial.Contracts();
                    late.Advance(21600);
                    Assert(late.Number==4 && late.Pick(21600,2,true,true,true)==0,"No backlog after death");
                    Assert(late.Pick(25600,2,true,true,false)==5,"Recovery after missing casts");
                    Console.WriteLine("Nulgath checks passed for solo Contracts, alternating, missed timings and manual exclusion.");
                    var who=FriendTrial.DefaultPilot;
                    var accounts=FriendTrial.DefaultCarriers;
                    var p=FriendTrial.Build(accounts,who,owned);
                    Assert(p.Ok,string.Join(" ",p.Notes));
                    Assert(p.Roster.SequenceEqual(new[]{"Example02","Example01","Example04"},ci),"Unexpected owners");
                    Assert(p.Classes.SequenceEqual(new[]{"Chaos Avenger","Chrono ShadowHunter","Dark Glaceran Warlord"},ci),"Unexpected roles");
                    Assert(FriendTrial.Build("Example04, Example01, Example02",who,owned).Roster.SequenceEqual(p.Roster,ci),"Order changed roles");
                    Assert(!FriendTrial.Build(accounts,"Example01",owned).Ok,"Manual account scripted");
                    Assert(!FriendTrial.Build(accounts,"",owned).Ok,"Unnamed pilot");
                    Assert(!FriendTrial.Build("Example01,Example02",who,owned).Ok,"Missing carrier");
                    Assert(!FriendTrial.Build("Example02,Example02,Example01",who,owned).Ok,"Duplicate carrier");
                    Assert(!FriendTrial.Build("Example02,Example03,Example04",who,owned).Ok,"Missing DPS");
                    var ap=FriendTrial.Build(accounts,who,owned,true);
                    Assert(ap.Ok && ap.Roster.SequenceEqual(p.Roster,ci) && ap.Classes.SequenceEqual(new[]{"Chaos Avenger","Chrono ShadowHunter","ArchPaladin"},ci),"AP trial changed roles");
                    var noAp=owned.ToDictionary(x=>x.Key,x=>x.Value.Where(c=>!ci.Equals(c,"ArchPaladin")).ToArray(),ci);
                    Assert(!FriendTrial.Build(accounts,who,noAp,true).Ok,"Missing AP accepted");
                    Console.WriteLine("Warden AP: "+string.Join(", ",ap.Roster.Zip(ap.Classes,(u,c)=>u+"="+c)));
                    var alternate=FriendTrial.Build("Example03,Example01,Example04","Example02",owned);
                    Assert(alternate.Ok && alternate.Roster[0]=="Example03","Manual main not replaced");
                    var all=p.Roster.Append(who.ToUpperInvariant());
                    Assert(FriendTrial.Present(all,p.Roster,who),"Correct party");
                    Assert(!FriendTrial.Present(all.Skip(1),p.Roster,who),"Missing carrier in map");
                    Assert(!FriendTrial.Present(p.Roster,p.Roster,who),"No manual player");
                    Assert(!FriendTrial.Present(p.Roster.Append("Other"),p.Roster,who),"Wrong player");
                    Assert(!FriendTrial.Present(all.Append("Extra"),p.Roster,who),"Extra player");
                    Assert(!FriendTrial.Open(false,100,99),"Roster lost");
                    Assert(!FriendTrial.Open(true,0,0) && !FriendTrial.Open(true,100,0),"Missing or dead boss");
                    Assert(!Enumerable.Repeat(100,300).Any(hp=>FriendTrial.Open(true,100,hp)),"Timeout pulled");
                    Assert(FriendTrial.Open(true,100,99),"Tag ignored");
                    Assert(!FriendTrial.Won("Defeated",true,false,null),"Missing boss counted");
                    Assert(!FriendTrial.Won("Defeated",false,true,0),"Wrong room counted");
                    Assert(!FriendTrial.Won("Reset",true,true,0),"Wipe counted");
                    Assert(!FriendTrial.Won("Stopped",true,false,0),"Stop counted");
                    Assert(FriendTrial.Won("Defeated",true,false,0) && FriendTrial.Won("Defeated",true,true,null),"No kill confirmation");
                    Console.WriteLine("Friend trial checks passed for "+who+" with "+string.Join(", ",p.Roster.Zip(p.Classes,(u,c)=>u+"="+c)));
                }
            }
            """; 
        using var ms=new MemoryStream();
        var emit=CSharpCompilation.Create("FriendTrial_"+Guid.NewGuid().ToString("N"),[CSharpSyntaxTree.ParseText(code)],Audit.Platform,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)).Emit(ms);
        if(!emit.Success) throw new Exception(string.Join("\n",emit.Diagnostics));
        using var scans=JsonDocument.Parse(File.ReadAllBytes(ownership));
        var owned=scans.RootElement.EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value.GetProperty("Classes").EnumerateArray()
            .Select(c=>c.GetProperty("Name").GetString()!).ToArray(),StringComparer.OrdinalIgnoreCase);
        Assembly.Load(ms.ToArray()).GetType("Test")!.GetMethod("Check")!.Invoke(null,[owned]);
    }
}
