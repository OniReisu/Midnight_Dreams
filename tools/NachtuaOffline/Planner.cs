using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Text.Json;
using System.Reflection;

static class Planner
{
    static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
    static void Check(bool ok,string msg) { if(!ok) throw new InvalidOperationException(msg); }
    static string[] Setting(CompilationUnitSyntax unit,string name)
    {
        var opt=unit.DescendantNodes().OfType<ObjectCreationExpressionSyntax>()
            .Where(o=>o.Type.ToString()=="Option<string>" && o.ArgumentList?.Arguments.FirstOrDefault()?.Expression.ToString()=="\""+name+"\"").Single();
        return ((LiteralExpressionSyntax)opt.ArgumentList!.Arguments.Last().Expression).Token.ValueText.Split(',',StringSplitOptions.TrimEntries);
    }

    // A standalone copy of only the pure methods. No Skua references, client objects, scripts or option paths.
    static Type Extract(Func<string,string> read)
    {
        CompilationUnitSyntax Parse(string file)=>CSharpSyntaxTree.ParseText(read(file)).GetCompilationUnitRoot();
        string Method(string file,string name)=>Parse(file).DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Single(n=>n.Identifier.Text==name).ToString();
        string TypeText(string file,string name)=>Parse(file).DescendantNodes().OfType<ClassDeclarationSyntax>()
            .Single(n=>n.Identifier.Text==name).ToString();
        var field=Parse("CarryRunner").DescendantNodes().OfType<FieldDeclarationSyntax>()
            .Single(n=>n.Declaration.Variables.Any(x=>x.Identifier.Text=="BuiltInSlotClasses"));
        var source="using System; using System.Linq; using System.Collections.Generic;\n"+
            TypeText("WeeklyCarry","CarryPlan")+"\npublic static class UltraCompositions {\n"+
            TypeText("UltraCompositions","PlanResult")+"\n"+field.ToString()+"\n"+
            string.Join("\n",new[]{"Permutations","AssignOwnedRoles","DragoJobs","HardCarryClasses"}.Select(m=>Method("UltraCompositions",m)))+"\n"+
            string.Join("\n",(read("WeeklyCarry").Contains("CarryPlan IncludeEmperor(") ? new[]{"Same","Bits","MakePlan","IncludeEmperor"} : new[]{"Same","Bits","MakePlan"}).Select(m=>Method("WeeklyCarry",m)))+"\n}";
        var tree=CSharpSyntaxTree.ParseText(source);
        var compilation=CSharpCompilation.Create("Planner_"+Guid.NewGuid().ToString("N"),[tree],Audit.Platform,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,concurrentBuild:false));
        using var bytes=new MemoryStream();
        var emit=compilation.Emit(bytes);
        Check(emit.Success,string.Join("\n",emit.Diagnostics));
        return Assembly.Load(bytes.ToArray()).GetType("UltraCompositions")!;
    }

    static readonly Dictionary<string,string[]> Aliases=new(CI)
    {
        ["LR"]=["Legion Revenant"], ["SC"]=["StoneCrusher","Infinity Titan"], ["AP"]=["ArchPaladin"], ["LOO"]=["Lord of Order"],
        ["KE"]=["King's Echo","Kings Echo"], ["VDK"]=["Verus DoomKnight"], ["AI"]=["Arcana Invoker"],
        ["LC"]=["LightCaster"], ["DOT"]=["Dragon of Time"], ["CSS"]=["Chrono ShadowSlayer","Chrono ShadowHunter"],
        ["AF"]=["ArchFiend"], ["PCM"]=["Paladin Chronomancer","Obsidian Paladin Chronomancer"],
        ["Martial Artist"]=["Martial Artist","Master Martial Artist"],
        ["Chaos Slayer"]=["Chaos Slayer","Chaos Slayer Berserker","Chaos Slayer Mystic","Chaos Slayer Thief","Chaos Slayer Cleric","Chaos Champion Prime","Dark Chaos Berserker"]
    };
    static string[] Names(string token)
    {
        if(Aliases.TryGetValue(token,out var names)) return names;
        Check(token.Length>4,"Unknown short code "+token);
        return [token];
    }

    public static object Run(Func<string,string> read,byte[] fixture,bool controls)
    {
        var source=Extract(read);
        if(source.GetMethod("IncludeEmperor") is MethodInfo pin)
        {
            var type=pin.ReturnType;
            var plan=Activator.CreateInstance(type)!;
            string[] accounts=["Lead","Clear","Waiting","Target","Example05"];
            type.GetField("Roster")!.SetValue(plan,accounts[..4]);
            type.GetField("Carried")!.SetValue(plan,new[]{"Target"});
            var statuses=accounts.ToDictionary(n=>n,n=>n=="Clear"?0:1,CI);
            var pinned=pin.Invoke(null,[plan,accounts,statuses])!;
            Check(((string[])type.GetField("Roster")!.GetValue(pinned)!).SequenceEqual(new[]{"Lead","Example05","Waiting","Target"}),"TE owner displaced lead or target");
            statuses.Remove("Example05");
            Check((bool)type.GetField("Done")!.GetValue(pin.Invoke(null,[plan,accounts,statuses]))!,"TE allowed absent owner");
            Console.WriteLine("TE scheduling checks passed for present and missing owner.");
        }
        var auto=CSharpSyntaxTree.ParseText(read("CarryRunner")).GetCompilationUnitRoot().DescendantNodes()
            .OfType<MethodDeclarationSyntax>().Single(m=>m.Identifier.Text=="AutoLineup");
        var oracleExcluded=auto.DescendantNodes().OfType<ArgumentSyntax>()
            .Any(a=>a.NameColon?.Name.Identifier.Text=="excludedClasses" &&
                a.Expression.DescendantNodes().OfType<LiteralExpressionSyntax>().Any(l=>l.Token.ValueText=="Oracle"));
        Check(oracleExcluded,"AUTO missing explicit Oracle exclusion");
        var warnings=new List<string>();
        if (read("UltraDrakathNacht").Contains("Nachtua.PaladinChronomancer()") &&
            read("UltraCompositions").Contains("\"Phantasm Chronomancer\", \"PCM\""))
            warnings.Add("Drakath expects Paladin Chronomancer but the role table aliases PCM to Phantom Chronomancer. This matrix uses the actual fight class.");
        foreach(var message in warnings) Console.WriteLine("Review: "+message);
        var presetField=source.GetField("BuiltInSlotClasses",BindingFlags.NonPublic|BindingFlags.Static)!;
        var table=(Dictionary<string,string[]>)presetField.GetValue(null)!;
        var match=source.GetMethod("AssignOwnedRoles")!;
        var ok=match.ReturnType.GetField("Ok")!;
        string[]? Assign(string[] team,string[][] jobs,Dictionary<string,string[]> owned)
        {
            var result=match.Invoke(null,[team,jobs,owned])!;
            if(!(bool)ok.GetValue(result)!)return null;
            var roster=(string[])match.ReturnType.GetField("Roster")!.GetValue(result)!;
            var classes=(string[])match.ReturnType.GetField("Classes")!.GetValue(result)!;
            Check(roster.Length==jobs.Length && roster.Distinct(CI).Count()==team.Length && roster.All(a=>team.Contains(a,CI)),"Invalid roster");
            for(int i=0;i<jobs.Length;i++)
                Check(owned[roster[i]].Contains(classes[i],CI) && jobs[i].Contains(classes[i],CI),"Invalid assignment");
            return roster;
        }
        var dummy=new Dictionary<string,string[]>(CI){["A"]=["One","Two"],["B"]=["One"],["C"]=["Three"],["D"]=["Fourth"]};
        string[][] cases=[["One"],["Two"],["Three"],["Four","Fourth"]];
        string[] test=["A","B","C","D"];
        Check(Assign(test,cases,dummy)?.SequenceEqual(["B","A","C","D"])==true,"Unique-owner backtracking");
        Check(Assign(["B","A","D","C"],cases,dummy)?.SequenceEqual(["B","A","C","D"])==true,"Order dependence");
        Check(Assign(["A","A","C","D"],cases,dummy)==null,"Duplicate accepted");
        Check(Assign(["A","Missing","C","D"],cases,dummy)==null,"Missing scan accepted");
        dummy["B"]=["Three"];
        Check(Assign(test,cases,dummy)==null,"Overlapping ownership accepted");
        Console.WriteLine("Planner controls passed: backtracking, reordering, alias, duplicate, missing scan, overlap.");
        if(controls)return new {};
        var config=CSharpSyntaxTree.ParseText(read("0CarryUltrasNacht")).GetCompilationUnitRoot();
        var pool=Setting(config,"CarryPool");
        var roster=Setting(config,"Accounts");
        var targets=roster.Except(pool,CI).ToArray();
        Check(pool.Length==4 && roster.Distinct(CI).Count()==roster.Length && pool.All(n=>roster.Contains(n,CI)),"Invalid 3+1 configuration");
        using var data=JsonDocument.Parse(fixture);
        var owned=data.RootElement.EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value.GetProperty("Classes").EnumerateArray()
            .Select(c=>c.GetProperty("Name").GetString()!).ToArray(),CI);
        var forgeSnapshots=data.RootElement.EnumerateObject().Count(p=>roster.Contains(p.Name,CI)&&p.Value.TryGetProperty("ForgeEnhancements",out _));
        // Older exports still contain Acheron. Count only current, distinct unlocks.
        var tracked=ForgeReadiness.BeforeUltras.Select(x=>x.Id).ToHashSet();
        var checks=data.RootElement.EnumerateObject().Where(p=>roster.Contains(p.Name,CI))
            .Where(p=>p.Value.TryGetProperty("ForgeEnhancements",out var rows)&&rows.ValueKind==JsonValueKind.Array)
            .SelectMany(p=>p.Value.GetProperty("ForgeEnhancements").EnumerateArray()
                .Where(r=>r.TryGetProperty("QuestID",out var id)&&id.TryGetInt32(out var q)&&tracked.Contains(q))
                .GroupBy(r=>r.GetProperty("QuestID").GetInt32())
                .Select(g=>g.Count()==1 && g.First().TryGetProperty("Status",out var s)?s.GetString():"Unknown")).ToArray();
        int expected=tracked.Count*roster.Length, unlocked=checks.Count(x=>x=="Unlocked"), locked=checks.Count(x=>x=="Locked");
        var forgeReadiness=new {perAccount=tracked.Count,expected,unlocked,locked,unknown=expected-unlocked-locked};
        Console.WriteLine($"Forge checks: {unlocked}/{expected} unlocked, {locked} locked, {forgeReadiness.unknown} unknown. Pre-Ultra Forge checks only. Ultra rewards are tracked separately.");
        var missing=roster.Where(x=>!owned.ContainsKey(x)).ToArray();
        var makePlan=source.GetMethod("MakePlan")!;
        var status=roster.ToDictionary(a=>a,a=>1,CI);
        var attempts=new Dictionary<string,int>(CI);
        (bool done, string[] party, string[] carried) Next()
        {
            var p=makePlan.Invoke(null,[roster,pool,status,1,attempts,3])!;
            object Prop(string key)=>makePlan.ReturnType.GetField(key)!.GetValue(p)!;
            return ((bool)Prop("Done"),(string[])Prop("Roster"),(string[])Prop("Carried"));
        }
        var first=Next();
        Check(!first.done && first.party.SequenceEqual(pool,CI) && first.carried.Length==0,"Carrier round");
        foreach(var a in pool)status[a]=0;
        foreach(var a in targets)
        {
            var round=Next();
            Check(!round.done && round.carried.SequenceEqual([a],CI) && round.party.Contains(pool[0],CI)
                && round.party.Count(p=>pool.Contains(p,CI))==3 && round.party.Contains(a,CI),"3+1 scheduling");
            status[a]=0;
        }
        Check(Next().done,"Planner did not terminate");
        var hard=source.GetMethod("HardCarryClasses",BindingFlags.NonPublic|BindingFlags.Static)!;
        foreach(var boss in table.Keys.Select(k=>k.Split('|')[0]).Distinct().ToList())
        {
            var classes=(string[])hard.Invoke(null,[boss])!;
            Check(classes.SequenceEqual(["Chaos Avenger","Guardian",boss is "UltraSpeaker" or "UltraDage"?"Legion Revenant":"Lord of Order","ArchPaladin"],CI),"HARDcarry "+boss);
            table.Add(boss+"|HARDcarry",classes);
        }
        var drago=(string[][])source.GetMethod("DragoJobs")!.Invoke(null,null)!;
        var rows=new List<object>();
        int possible=0,total=0,withLead=0,leadMatches=0;
        foreach(var pair in table)
        {
            var jobs=pair.Key.EndsWith("|DragoDualTest") ? drago : pair.Value.Select(Names).ToArray();
            Check(jobs.Length==4 && jobs.All(j=>j.Length>0),"Unsupported preset "+pair.Key);
            int legal=0,other=0;
            var byTarget=new List<string>();
            foreach(var a in targets)
            {
                var mask="";
                for(int omit=0;omit<pool.Length;omit++)
                {
                    var team=pool.Where((_,i)=>i!=omit).Append(a).ToArray();
                    var assignment=Assign(team,jobs,owned);
                    bool success=assignment!=null;
                    if(success) {
                        if(omit==0)other++;else { legal++; leadMatches++; }
                        possible++;
                    }
                    if(omit!=0)withLead++;
                    total++;
                    mask+=success?"1":"0";
                }
                byTarget.Add(mask);
            }
            var absent=jobs.Where(j=>!roster.Any(a=>owned.TryGetValue(a,out var list)&&j.Intersect(list,CI).Any())).Select(j=>j[0]).ToArray();
            rows.Add(new{preset=pair.Key,jobs,withLead=legal,withoutLead=other,absent,byTarget});
        }
        Console.WriteLine($"{table.Count} presets, {targets.Length} targets. {possible}/{total} exact ownership matches, {leadMatches}/{withLead} with the lead. {forgeSnapshots} Forge snapshots.");
        return new {poolSize=pool.Length,targetCount=targets.Length,missingScans=missing.Length,forgeSnapshots,forgeReadiness,total,possible,withLead,leadMatches,oracleExcluded,warnings,rows};
    }
}
