using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System.Runtime.Loader;

static partial class Audit
{
    // ScriptManager uses the filename stem for both the root and each include.
    // Classes with different names can still collide in the same load context.
    static IEnumerable<string> AssemblyNameErrors(IEnumerable<string> paths) =>
        paths.GroupBy(p=>Path.GetFileNameWithoutExtension(p),CI).Where(g=>g.Count()>1)
             .Select(g=>"Duplicate assembly "+g.Key+" from "+string.Join(", ",g));

    static int VerifyAssemblyLoads(string path)
    {
        var roots=Sources.Keys.Where(k=>k.StartsWith("Nachtborn/",StringComparison.OrdinalIgnoreCase) ||
            k is "Army/ArmyCoordinator.cs" or "Army/ArmyAssist.cs").OrderBy(k=>k,CI).ToArray();
        if(Environment.GetEnvironmentVariable("NACHT_UPDATE_ENTRIES") is string selected)
        {
            roots=System.Text.Json.JsonSerializer.Deserialize<string[]>(File.ReadAllText(selected))!;
            foreach(var k in roots)if(!Sources.ContainsKey(k))throw new FileNotFoundException(k);
        }
        else if(Environment.GetEnvironmentVariable("FULL_FORGE_CHECK")=="1")
        {
            roots=new[]{"Army/ForgeArmyNacht.cs","NachtsUltras/ClassOwnershipScannerNacht.cs",
                "NachtsUltras/OvernightUltraPrepNacht.cs","NachtsUltras/ArmyPrerequisiteCheckerNacht.cs"};
            foreach(var k in roots)if(!Sources.ContainsKey(k))throw new FileNotFoundException(k);
        }
        else if(Environment.GetEnvironmentVariable("FORGE_ARMY_ONLY")=="1")
        {
            roots=new[]{"Army/ForgeArmyNacht.cs"};
            if(!Sources.ContainsKey(roots[0]))throw new FileNotFoundException(roots[0]);
        }
        else if(Environment.GetEnvironmentVariable("NACHT_ULTRAS_ONLY")=="1")
        {
            roots=Sources.Keys.Where(k=>k.StartsWith("NachtsUltras/",StringComparison.OrdinalIgnoreCase)
                && !k.StartsWith("NachtsUltras/test/",StringComparison.OrdinalIgnoreCase)
                && k.EndsWith("Nacht.cs",StringComparison.OrdinalIgnoreCase)).OrderBy(k=>k,CI).ToArray();
            if(roots.Length<41) throw new Exception($"Only {roots.Length} Nacht entries found.");
            foreach(string key in roots)
                if(!System.Text.RegularExpressions.Regex.IsMatch(Sources[key],@"(?im)^name:[ 	]*[^
]+ Nacht
?$"))
                    throw new Exception("Missing Nacht display suffix: "+key);
        }
        else if(Environment.GetEnvironmentVariable("KEZEROTH_ONLY")=="1")
        {
            roots=new[]{"NachtsUltras/Extras/SevenPlayerUltras/KezerothNacht.cs"};
            if(!Sources.ContainsKey(roots[0]))throw new FileNotFoundException(roots[0]);
        }
        else if(!roots.Contains("Nachtborn/00NachtbornMaster.cs",CI))
            throw new FileNotFoundException("Select a Scripts folder containing Nachtborn/00NachtbornMaster.cs with -Backup.");
        var missing=new HashSet<string>(CI);
        var graphs=roots.ToDictionary(k=>k,k=>Dependencies(k,missing),CI);
        if(missing.Count>0)throw new Exception(string.Join("\n",missing));
        var collisions=graphs.Where(x=>AssemblyNameErrors(x.Value).Any()).ToArray();
        Console.WriteLine($"{roots.Length} entry graphs, {collisions.Length} with duplicate assembly names.");
        foreach(var error in collisions.SelectMany(x=>AssemblyNameErrors(x.Value)).Distinct())Console.WriteLine(error);
        var binaries=new Dictionary<string,byte[]>(CI);
        var references=new Dictionary<string,MetadataReference>(CI);
        var dependencies=graphs.Values.SelectMany(g=>g).Distinct(CI)
            .ToDictionary(k=>k,k=>Dependencies(k,missing),CI);
        // Compile each source in isolation with only its transitive includes.
        // A flat compilation can hide both collisions and missing direct dependencies.
        var failures=new Dictionary<string,string[]>(CI);
        foreach(var (file,graph) in dependencies.OrderBy(x=>x.Value.Count))
        {
            var deps=graph.Where(p=>!CI.Equals(p,file)).ToArray();
            if(deps.Any(p=>!references.ContainsKey(p)))continue;
            var refs=Refs.Concat(deps.Select(p=>references[p]));
            var comp=CSharpCompilation.Create(Path.GetFileNameWithoutExtension(file),[Tree(file)],refs,Options);
            using var stream=new MemoryStream();
            var result=comp.Emit(stream);
            if(!result.Success)
            {
                failures[file]=result.Diagnostics.Where(d=>d.Severity==DiagnosticSeverity.Error).Select(d=>d.ToString()).ToArray();
                Console.WriteLine(file+" "+string.Join(" | ",failures[file].Take(2)));
                continue;
            }
            binaries[file]=stream.ToArray();
            references[file]=MetadataReference.CreateFromImage(binaries[file],filePath:file);
        }
        int loaded=0;
        foreach(var (entry,graph) in graphs)
        {
            var context=new AssemblyLoadContext("Offline-"+entry,isCollectible:true);
            try
            {
                foreach(var file in graph.OrderBy(p=>dependencies[p].Count))
                {
                    if(!binaries.TryGetValue(file,out var bytes))continue;
                    try{using var stream=new MemoryStream(bytes,false);context.LoadFromStream(stream);}
                    catch(FileLoadException ex)
                    {
                        Console.WriteLine(entry+" / "+file+" / "+ex.Message);
                        failures[entry]=[ex.Message];
                    }
                }
                if(graph.All(binaries.ContainsKey) && !failures.ContainsKey(entry))loaded++;
            }
            finally{context.Unload();}
        }
        Console.WriteLine($"{path}: emitted {binaries.Count}/{dependencies.Count} distinct assemblies. Loaded {loaded}/{graphs.Count} graphs.");
        return loaded==graphs.Count && loaded>0 && collisions.Length==0 ? 0 : 1;
    }
}
