using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Text.RegularExpressions;
static class NachtbornLibraryChecks
{
    static string HelperPath(string path)=>path.Replace('\\','/') switch
    {
        "CoreHollowborn.cs"=>"NachtCoreHollowborn.cs",
        "Materials/HollowSoul.cs"=>"Materials/NachtHollowSoul.cs",
        var other=>other
    };
    public static void Run(string root,string backup)
    {
        string work=Path.Combine(root,"NachtsUltras-ClassData","working","Nachtborn");
        var mapped=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(string source in new[]{"Hollowborn","Story/Hollowborn"})
            foreach(string file in Directory.EnumerateFiles(Path.Combine(backup,source),"*.cs",SearchOption.AllDirectories))
                mapped[Path.GetRelativePath(backup,file).Replace('\\','/')]=(source=="Hollowborn"?"":"Story/")+Path.GetRelativePath(Path.Combine(backup,source),file);
        foreach(var source in new[]{"Other/Classes/NoClassClasses/NoHollowbornClass.cs","Farm/REP/HollowbornREP.cs","Dailies/NCSGem.cs","Other/TreasureHunts/LazuresReawakening.cs","Other/MergeShops/LaeWeddingMerge.cs","Other/MergeShops/FactionBannersMerge.cs","Other/MergeShops/YulgarsDualWieldMerge.cs","Other/MergeShops/YulgarsDualWieldDropOffMerge.cs"})
            mapped[source]=source;
        string session=File.ReadAllText(Path.Combine(work,"NachtbornSession.cs"));
        if(session.Contains("if(main)") || session.Split("task();").Length!=2)
            throw new Exception("Priority carrier still skips its quest callback");
        int tasks=0,libs=0;
        var classes=new HashSet<string>();
        foreach(var (source,copy) in mapped)
        {
            string original=File.ReadAllText(Path.Combine(backup,source)),code=File.ReadAllText(Path.Combine(work,copy));
            var tree=CSharpSyntaxTree.ParseText(code).GetRoot();
            var launch=tree.DescendantNodes().OfType<MethodDeclarationSyntax>().Single(m=>m.Identifier.Text=="ScriptMain").ToString();
            string cls=tree.DescendantNodes().OfType<ClassDeclarationSyntax>().First().Identifier.Text;
            if(!classes.Add(cls) || !cls.StartsWith("Nacht")) throw new Exception("Non-unique type "+copy);
            if(original.Contains("Core.RunCore();")){libs++;if(!launch.Contains("Core.RunCore();") && !launch.Contains("CoreBots.Instance.RunCore();"))throw new Exception(copy);}
            else
            {
                tasks++;
                if(!launch.Contains("NachtbornSession.Run(") || !code.Contains("//cs_include Scripts/Nachtborn/NachtbornSession.cs"))
                    throw new Exception("Unconnected runner "+copy);
            }
            if(copy.Contains("HollowbornVindicator(") && !launch.Contains("Core.CheckInventory(94357"))
                throw new Exception("Unverified weekly reward: "+copy);
            if(original.Contains("Core.RunCore();") && !code.Contains("name: null"))
                throw new Exception("Library visible as a runnable script: "+copy);
            foreach(Match m in Regex.Matches(original,@"(?im)^//cs_include Scripts/([^\r\n]+\.cs)"))
                if(mapped.TryGetValue(m.Groups[1].Value.Replace('\\','/'),out var dep)
                    && !code.Contains("Scripts/Nachtborn/"+HelperPath(dep),StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Stale dependency: "+copy+" -> "+dep);
            if(copy.EndsWith("2FiendsPurgatory.cs") && (!code.Contains("NachtbornSession.Current.Purgatory") ||
                code.Contains("UpdateQuest(10030)") || code.Contains("Core.HuntMonster(\"voidsalek\"")))throw new Exception("Purgatory bypass");
        }
        Console.WriteLine($"Library: {tasks} army entry points, {libs} core dependencies, {classes.Count} distinct classes.");
    }
}
