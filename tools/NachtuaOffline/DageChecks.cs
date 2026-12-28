using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Reflection;

static class DageChecks
{
    // Exercise the real loadout selector without a Bot or any game assembly.
    public static void Run(string text)
    {
        var root=CSharpSyntaxTree.ParseText(text).GetCompilationUnitRoot();
        var methods=root.DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Where(n=>n.Identifier.Text is "GetClassPreset" or "UsesFullPotionSet" or "IsTestDauntlessUser" or "ApplyDageLoadout");
        var modes=root.DescendantNodes().OfType<EnumDeclarationSyntax>().Single(e=>e.Identifier.Text=="ArmyComposition");
        var code="""
        using System;
        using System.Linq;
        public class Probe {
            enum WeaponSpecial { Other, Health_Vamp, Dauntless }
            enum CapeSpecial { Other, Vainglory }
            class ClassPreset {
                public int[] Skills = { 1, 2 };
                public WeaponSpecial WeaponEnhancement;
                public WeaponSpecial[] WeaponEnhancementFallbacks = { WeaponSpecial.Other };
                public CapeSpecial CapeEnhancement;
                public string CombatPotion="Original";
            }
            int slot;
            bool useCustomLineup;
            string customLineup="Probe";
            ArmyComposition armyComposition;
            Probe Nachtua => this;
            bool IsArmyPlayer(int i)=>slot==i;
            ClassPreset supplied=new();
            ClassPreset CustomPresetForArmy(string boss,string name)=>supplied;
            ClassPreset KathoolAdept()=>new();
            ClassPreset KingsEcho()=>new();
            ClassPreset VerusDoomKnight()=>new();
            ClassPreset ChronoShadowHunter(bool gunslingerMode)=>new();
            ClassPreset LegionRevenant()=>new();
            ClassPreset ArchPaladin()=>new();
            ClassPreset StoneCrusher()=>new();
            ClassPreset ArchFiend()=>new();
            ClassPreset LordOfOrder()=>new();
            public static void Verify(){
                foreach(var custom in new[]{true,false})
                foreach(var mode in new[]{ArmyComposition.Default,ArmyComposition.Stable,ArmyComposition.Pay2Win,ArmyComposition.Test,ArmyComposition.Reliable})
                for(int i=1;i<=4;i++){
                    var test=new Probe{useCustomLineup=custom,armyComposition=mode,slot=i};
                    var p=test.GetClassPreset();
                    bool special=mode==ArmyComposition.Pay2Win && i>=3;
                    if((custom && p!=test.supplied) || p.WeaponEnhancement!=(special?WeaponSpecial.Dauntless:WeaponSpecial.Health_Vamp)
                      || !p.WeaponEnhancementFallbacks.SequenceEqual(special?new[]{WeaponSpecial.Health_Vamp}:Array.Empty<WeaponSpecial>())
                      || p.CapeEnhancement!=CapeSpecial.Vainglory)
                        throw new Exception($"Dage custom={custom}, mode={mode}, slot={i}: {p.WeaponEnhancement}, {p.CapeEnhancement}");
                }
            }
        """+"\n"+modes+"\n"+string.Join("\n",methods.Select(m=>m.ToString()))+"\n}";
        var assembly=CSharpCompilation.Create("DageProbe",[CSharpSyntaxTree.ParseText(code)],Audit.Platform,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,concurrentBuild:false));
        using var bytes=new MemoryStream();
        var emit=assembly.Emit(bytes);
        if(!emit.Success) throw new Exception(string.Join("\n",emit.Diagnostics));
        Assembly.Load(bytes.ToArray()).GetType("Probe")!.GetMethod("Verify")!.Invoke(null,null);
        Console.WriteLine("Dage passed 40 loadout cases across custom and built-in modes.");
    }
}
