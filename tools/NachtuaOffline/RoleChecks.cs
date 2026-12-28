using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Reflection;
using Newtonsoft.Json.Linq;

static class RoleChecks
{
    public static void Run(string root, string options)
    {
        var dir=Path.Combine(root,"NachtsUltras-ClassData/working");
        CompilationUnitSyntax Parse(string file)=>CSharpSyntaxTree.ParseText(File.ReadAllText(Path.Combine(dir,"NachtsUltras",file+".cs"))).GetCompilationUnitRoot();
        var unit=Parse("UltraCompositions");
        var roles=unit.DescendantNodes().OfType<ClassDeclarationSyntax>().Single(t=>t.Identifier.Text=="Roles");
        var outer=unit.Members.OfType<ClassDeclarationSyntax>().Single();
        var owned=outer.Members.OfType<MethodDeclarationSyntax>().Single(m=>m.Identifier.Text=="LoadOwned");
        var methods=outer.Members.OfType<MethodDeclarationSyntax>().Where(m=>new[]{"PlanLineup","Suggest","Permutations","IsTimeEmperor","IsEmperorOwner","ApplyEmperorOwnership","PinEmperor"}.Contains(m.Identifier.Text));
        var helpers=string.Join("\n",methods.Select(m=>m.ToString()).Concat(outer.Members.OfType<ClassDeclarationSyntax>().Where(t=>t.Identifier.Text is "PlanResult" or "Suggestion").Select(t=>t.ToString())));
        var core=Parse("NachtuaUltraCore");
        var rotation=core.DescendantNodes().OfType<MethodDeclarationSyntax>().SingleOrDefault(m=>m.Identifier.Text=="TimeEmperorSkillEngine");
        string code="""
        using System; using System.Linq; using System.IO; using System.Text; using System.Text.RegularExpressions;
        using System.Collections.Generic; using Newtonsoft.Json.Linq;
        public static class ClientFileSources {
            public static string SkuaScriptsDIR="", SkuaOptionsDIR="";
        }
        public static class UltraCompositions {
            public static string ClassDataPath => Path.Combine(ClientFileSources.SkuaScriptsDIR,"NachtsUltras","ClassData.json");
            public static string ResolveClass(string cls)=>cls;
        """ + owned.ToString().Replace("Global\\NachtsUltras_ClassOwnership","Offline_"+Guid.NewGuid().ToString("N"))+roles.ToString()+helpers+"""
            public static string Report(string scripts,string options) {
                ClientFileSources.SkuaScriptsDIR=scripts;
                ClientFileSources.SkuaOptionsDIR=options;
                return Roles.BuildReport();
            }
        }
        public class Checks {
            public static void Test() {
                var team=new[] {"One","Two","Three","Example05"};
                string[] lineup={"Time Emperor","Lord of Order","ArchPaladin","Chaos Avenger"};
                var data=team.ToDictionary(n=>n,n=>lineup,StringComparer.OrdinalIgnoreCase);
                if(!UltraCompositions.IsTimeEmperor("TE") || !UltraCompositions.IsTimeEmperor("Chrysos Time Emperor")
                    || UltraCompositions.Roles.CanSoloTaunt("TE") || UltraCompositions.Roles.CanSoloTaunt("King's Echo")
                    || !UltraCompositions.Roles.CanSoloTaunt("Chrono Commandant"))throw new Exception("Invalid taunt eligibility");
                bool Plan(string[] names){
                    var plan=UltraCompositions.PlanLineup(names,Array.Empty<string>(),new[]{4},lineup,
                        n=>lineup,(n,c)=>true,c=>true);
                    return plan.Ok && plan.Roster[0]=="Example05";
                }
                if(!Plan(team)||Plan(team.Take(3).Append("Other").ToArray())) throw new Exception("TE owner lock failed");
                var picks=UltraCompositions.Suggest(4,new[]{1},new[]{"Time Emperor"},data,c=>true,30,true);
                if(!picks.Any() || picks.Any(p=>p.Accounts[Array.IndexOf(p.Classes,"Time Emperor")]!="Example05"))
                    throw new Exception("TE suggestion owner failed");
                data.Remove("Example05"); data.Add("Other",lineup);
                if(UltraCompositions.Suggest(4,new[]{1},new[]{"Time Emperor"},data,c=>true,30,true).Any()
                    || UltraCompositions.Suggest(4,new[]{1},new[]{"Time Emperor"},data,c=>true,30,true,includeOneAcquisition:true).Any())
                    throw new Exception("Team without Example05 offered TE");
            }
        }
        public class Fake {
            public Fake Bot=>this; public Fake Player=>this; public Fake Skills=>this; public Fake Target=>this;
            public int HP=1; public bool Alive=true, HasTarget=true;
            public int skillIndex; public int[] skillList={1,2,1,2,1,2,4};
            public int[] GetSkillList()=>skillList;
            public bool ready=true; public List<int> used=new();
            public bool replay=true; public bool CanUseSkill(int key)=>ready && (key!=4 || replay);
            public bool UseSkill(int key){ if(!ready)return false; used.Add(key); return true; }
        """ + rotation?.ToString()+"}";
        var assembly=CSharpCompilation.Create("Roles_"+Guid.NewGuid().ToString("N"),[CSharpSyntaxTree.ParseText(code)],
            Audit.Platform.Append(MetadataReference.CreateFromFile(typeof(JObject).Assembly.Location)),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,concurrentBuild:false));
        using var stream=new MemoryStream();
        var result=assembly.Emit(stream);
        if(!result.Success)throw new Exception(string.Join("\n",result.Diagnostics.Where(d=>d.Severity==DiagnosticSeverity.Error)));
        var compiled=Assembly.Load(stream.ToArray());
        string report=(string)compiled.GetType("UltraCompositions")!.GetMethod("Report")!.Invoke(null,[dir,options])!;
        Directory.CreateDirectory(Path.Combine(root,"tools/NachtuaOffline/results"));
        File.WriteAllText(Path.Combine(root,"tools/NachtuaOffline/results/ClassRoles.txt"),report);
        var carry=report.Split("== Carry capable ==")[1].Split("==")[0];
        if(!carry.Contains("Guardian") || !carry.Contains("Chrono ShadowHunter") || !report.Contains("Darkblood StormKing ?"))
            throw new Exception("Catalog roles missing after the first nullable CarryCapable flag.");
        if(!report.Contains("Account coverage") || report.Contains("Account themes"))throw new Exception("Missing account coverage");
        if(rotation==null) throw new Exception("Missing rotation");
        compiled.GetType("Checks")!.GetMethod("Test")!.Invoke(null,null);
        var type=compiled.GetType("Fake")!;
        dynamic fake=Activator.CreateInstance(type)!;
        void Tick()=>type.GetMethod("TimeEmperorSkillEngine",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(fake,null);
        fake.ready=false; Tick(); fake.ready=true; fake.Alive=false; Tick(); fake.Alive=true;
        for(int i=0;i<14;i++) Tick();
        if(!Enumerable.SequenceEqual<int>(fake.used,new[]{1,2,1,2,1,2,4,1,2,1,2,1,2,4})) throw new Exception("Time Emperor sequence failed");
        fake.used.Clear(); fake.replay=false;
        for(int i=0;i<8;i++) Tick();
        fake.replay=true; Tick();
        if(!Enumerable.SequenceEqual<int>(fake.used,new[]{1,2,1,2,1,2,1,2,4}))throw new Exception("Replay cooldown stalled the opener");
        Console.WriteLine("Role catalog, coverage and Time Emperor controls passed.");
    }
}
