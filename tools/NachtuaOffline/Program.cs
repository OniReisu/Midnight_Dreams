using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Reflection;
using System.Security.Cryptography;

static partial class Audit
{
    const string N = "NachtsUltras/";
    static readonly StringComparer CI = StringComparer.OrdinalIgnoreCase;
    static readonly Regex Include = new(@"(?im)^[ \t]*//cs_include[ \t]+([^\r\n]+?\.cs)[ \t]*\r?$");
    static readonly CSharpCompilationOptions Options = new(OutputKind.DynamicallyLinkedLibrary, concurrentBuild:false);
    internal static readonly List<MetadataReference> Platform = new();
    static readonly List<MetadataReference> Refs = new();
    static string Imports = "";
    static readonly Dictionary<string,SyntaxTree> Trees = new(CI);
    static readonly Dictionary<string,string> Sources = new(CI);

    static string[] Errors(IEnumerable<SyntaxTree> trees) =>
        CSharpCompilation.Create("OfflineCheck",trees,Refs,Options).GetDiagnostics()
            .Where(d=>d.Severity==DiagnosticSeverity.Error).Select(d=>d.ToString()).Distinct().ToArray();

    static HashSet<string> Dependencies(string entry, HashSet<string> errors)
    {
        var seen = new HashSet<string>(CI);
        void Visit(string name)
        {
            if (!seen.Add(name)) return;
            foreach(Match m in Include.Matches(Sources[name]))
            {
                string file = m.Groups[1].Value.Trim().Replace('\\','/');
                if (file.StartsWith("Scripts/",StringComparison.OrdinalIgnoreCase)) file = file[8..];
                if (!Sources.ContainsKey(file)) { errors.Add(name+" -> "+file); continue; }
                Visit(file);
            }
        }
        Visit(entry);
        return seen;
    }

    static void ReadSources(string path,string prefix)
    {
        foreach (string f in Directory.EnumerateFiles(path,"*.cs",SearchOption.AllDirectories))
        {
            var name=prefix+Path.GetRelativePath(path,f).Replace('\\','/');
            if (name.StartsWith("Cached-Scripts/",StringComparison.OrdinalIgnoreCase) || name.EndsWith("/ClassSkillScanner.cs",StringComparison.OrdinalIgnoreCase)) continue;
            string text=File.ReadAllText(f);
            if(Sources.TryGetValue(name,out var old) && old==text) continue;
            Sources[name]=text;
            Trees.Remove(name);
        }
    }
    static SyntaxTree Tree(string key)
    {
        if(!Trees.TryGetValue(key,out var tree))
            Trees[key]=tree=CSharpSyntaxTree.ParseText(Imports+"#line 1\n"+Sources[key],path:key);
        return tree;
    }

    static void Prepare(string root,string assemblyDir,string sdk)
    {
        foreach (var pack in new[]{"Microsoft.NETCore.App.Ref","Microsoft.WindowsDesktop.App.Ref"})
        {
            var version=Directory.GetDirectories(Path.Combine(sdk,"packs",pack),"10.*").OrderBy(p=>Version.Parse(Path.GetFileName(p))).Last();
            foreach(var f in Directory.GetFiles(Path.Combine(version,"ref","net10.0"),"*.dll"))
                Platform.Add(MetadataReference.CreateFromFile(f));
        }
        Refs.AddRange(Platform);
        foreach(var f in Directory.GetFiles(assemblyDir,"*.dll"))
        {
            if(Path.GetFileName(f).StartsWith("System.") || Path.GetFileName(f).StartsWith("Microsoft.CodeAnalysis")) continue;
            try { AssemblyName.GetAssemblyName(f); Refs.Add(MetadataReference.CreateFromFile(f)); }
            catch(BadImageFormatException) { }
        }
        var services=File.ReadAllText(Path.Combine(root,"Skua.Core/AppStartup/Services.cs"));
        var block=services.Split("compiler.AddNamespaces(new[]")[1].Split("});")[0];
        Imports=string.Concat(Regex.Matches(block,"\"([a-zA-Z0-9_.]+)\"").Select(m=>"using "+m.Groups[1].Value+";\n"));
        if(!Imports.Contains("using System.Timers;") || !Imports.Contains("using System.Windows.Forms;"))
            throw new Exception("Missing Nachtua imports");
    }

    static int Main(string[] args)
    {
        var (root,backup,ownership,assemblies,sdk,mode)=(args[0],args[1],args[2],args[3],args[4],args[5]);
        Prepare(root,assemblies,sdk);
        if(mode=="controls" || Environment.GetEnvironmentVariable("JOE_ONLY")=="1")
        {
            JoeChecks.Run(root);
            JoeCycleChecks.Run();
            JoeCycleChecks.RunClients(root);
            ForgeLoanChecks.Run(root);
            if(Environment.GetEnvironmentVariable("JOE_ONLY")=="1")return 0;
        }
        if(Environment.GetEnvironmentVariable("ULTRA_LOADOUT_GATE")=="1")
        {
            ReadSources(backup,"");
            int failures=0;
            foreach(string label in new[]{"installed","working"})
            {
                if(label=="working")
                    foreach(string dir in new[]{"NachtsUltras","NachtuaCore"})
                        ReadSources(Path.Combine(root,"NachtsUltras-ClassData/working",dir),dir+"/");
                ReadSources(Path.Combine(root,"deliverables/UltraLoadoutGate/after",label),"");
                Trees.Clear();
                var gateMissing=new HashSet<string>();
                var seen=new HashSet<string>();
                foreach(var entry in Sources.Keys.Where(x=>x.StartsWith(N) && !x.Contains("/test/") && !x.EndsWith("NachtuaUltraCore.cs")).Append("NachtuaCore/Includes/NachtsUltras/NachtuaUltraCore.cs"))
                {
                    var deps=Dependencies(entry,gateMissing);
                    if(!deps.Any(x=>x.EndsWith("NachtuaUltraCore.cs")) || !seen.Add(string.Join("|",deps.Order()))) continue;
                    var errors=Errors(deps.Select(Tree));
                    if(errors.Length>0){failures++; Console.WriteLine(entry+" "+errors[0]);}
                }
                Console.WriteLine($"{label} graphs {seen.Count}, missing {gateMissing.Count}, cumulative errors {failures}");
                if(seen.Count<10 || gateMissing.Count>0) failures++;
                Console.WriteLine(string.Join("\n",gateMissing.Take(3)));
                Planner.Run(file=>Sources[N+file+".cs"], File.ReadAllBytes(ownership),false);
            }
            return failures;
        }
        if(mode=="load")
        {
            ReadSources(backup,"");
            return VerifyAssemblyLoads(backup);
        }
        if(Environment.GetEnvironmentVariable("FRIEND_TRIAL_ONLY")=="1")
        {
            FriendTrialChecks.Run(backup,ownership);
            return 0;
        }
        if(Environment.GetEnvironmentVariable("KEZEROTH_ONLY")=="1")
        {
            KezerothChecks.Run(root,ownership);
            return 0;
        }
        NachtbornLibraryChecks.Run(root,backup);
        HollowbornChecks.Run(root,ownership);
        MasterChecks.Run(root);
        ArmyChecks.Run(root);
        ZubamiChecks.Run(root,ownership);
        ForgeChecks.Run();
        RoleChecks.Run(root,Path.GetDirectoryName(ownership)!);
        DageChecks.Run(File.ReadAllText(Path.Combine(root,"NachtsUltras-ClassData/working/NachtsUltras/UltraDageNacht.cs")));
        Sources["Fixture.cs"]="//cs_include Scripts/no-such-file.cs\nclass Fixture { Timer t; }";
        var missing=new HashSet<string>();
        Dependencies("Fixture.cs",missing);
        var timer=Errors([Tree("Fixture.cs")]);
        if(missing.Count!=1 || !timer.Any(e=>e.Contains("CS0104")) || Errors([CSharpSyntaxTree.ParseText(Imports+"class Example { System.Threading.Timer t; }")]).Length!=0)
            throw new Exception("Compiler or include controls failed: "+string.Join("\n",timer.Take(6)));
        Sources.Remove("Fixture.cs");
        Console.WriteLine("Controls passed: missing include, ambiguous Timer, qualified Timer.");
        ReadSources(backup,"");
        var fixture=mode=="controls"?Array.Empty<byte>():File.ReadAllBytes(ownership);
        var results=Path.Combine(root,"tools/NachtuaOffline/results");
        if(mode!="controls") Directory.CreateDirectory(results);
        int failure=0;
        var checkedGraphs=new Dictionary<string,string[]>();
        var baseline = new Dictionary<string,string>(Sources,CI);
        foreach(var label in new[]{"backup","workspace"})
        {
            if(label=="workspace")
            {
                ReadSources(Path.Combine(root,"NachtsUltras-ClassData/working/NachtsUltras"),N);
                var hollow=Path.Combine(root,"NachtsUltras-ClassData/working/Hollowborn");
                if(Directory.Exists(hollow)) ReadSources(hollow,"Hollowborn/");
                foreach(var sub in new[]{"Army","Nachtborn","NachtuaCore"})
                    ReadSources(Path.Combine(root,"NachtsUltras-ClassData/working",sub),sub+"/");
            }
            // Baselines made before the Nacht rename still have the original names.
            string Read(string file)
            {
                if(Sources.TryGetValue(N+file+".cs",out var source))return source;
                if(file.EndsWith("Nacht",StringComparison.Ordinal))return Sources[N+file[..^5]+"_LW.cs"];
                throw new FileNotFoundException(file);
            }
            var summary=Planner.Run(Read,fixture,mode=="controls");
            if(mode=="controls") continue;
            var roots=Sources.Keys.Where(k=>k.StartsWith(N,StringComparison.OrdinalIgnoreCase) || k is "Army/ArmyCoordinator.cs" or "Army/ArmyAssist.cs" || k.StartsWith("Nachtborn/") || k.StartsWith("Hollowborn/HollowbornNation/",StringComparison.OrdinalIgnoreCase)).Order().ToList();
            if(Environment.GetEnvironmentVariable("NACHTBORN_ONLY")=="1")
                roots=roots.Where(x=>x.StartsWith("Nachtborn/") || x.StartsWith("Army/")).ToList();
            if(Environment.GetEnvironmentVariable("MASTER_ONLY")=="1")
                roots=roots.Where(x=>x is "Nachtborn/00NachtbornMaster.cs" or "Nachtborn/0HollowbornArmy.cs").ToList();
            var changes=roots.Where(k=>!baseline.TryGetValue(k,out var b)||b!=Sources[k]).ToArray();
            var failed=new Dictionary<string,string[]>();
            var missingPaths=new HashSet<string>();
            var graphs=new Dictionary<string,int>();
            foreach (var entry in roots)
            {
                var paths=Dependencies(entry,missingPaths);
                graphs[entry]=paths.Count;
                var key=string.Join("\n",paths.Order().Select(k=>k+(changes.Contains(k,CI)?"|changed":"|base")));
                if(!checkedGraphs.TryGetValue(key,out var diagnostics))
                    checkedGraphs[key]=diagnostics=Errors(paths.Select(Tree));
                diagnostics=diagnostics.Concat(AssemblyNameErrors(paths)).ToArray();
                if(diagnostics.Length!=0)
                {
                    failed[entry]=diagnostics;
                    if(Environment.GetEnvironmentVariable("NACHTBORN_ONLY")=="1")
                        Console.WriteLine($"{entry}: "+string.Join(" | ",diagnostics.Take(3)));
                }
            }
            var report=new {label,ownershipHash=Convert.ToHexString(SHA256.HashData(fixture)),changes,graphs,missingPaths,failed,summary};
            File.WriteAllText(Path.Combine(results,label+".json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
            Console.WriteLine($"{label}: {roots.Count} C# roots, {changes.Length} changed, {missingPaths.Count} missing includes, {failed.Count} compile failures.");
            foreach(var issue in missingPaths.Concat(failed.Values.SelectMany(a=>a)).Distinct().Take(8)) Console.WriteLine(issue);
            if(missingPaths.Count+failed.Count>0) failure=1;
        }
        return failure;
    }
}
