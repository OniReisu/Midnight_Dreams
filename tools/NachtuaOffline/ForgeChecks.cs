using Newtonsoft.Json.Linq;

static class ForgeChecks
{
    public static void Run()
    {
        foreach(var (done,rank,status) in new (bool?,int?,string)[] {
            (false,7,"Locked"),(true,6,"Locked"),(true,7,"Unlocked"),(true,10,"Unlocked"),
            (null,7,"Unknown"),(true,null,"Unknown"),(false,0,"Locked")
        })
        {
            var rows=ForgeReadiness.Scan(q=>q==9466?done:true, _=>rank);
            if (rows.Count!=22 || ForgeReadiness.QuestIds.Contains(8820) || rows.Any(r=>r["Name"]?.ToString()=="Acheron")
                || ForgeReadiness.Excluded("Weapon","Valiance") || !ForgeReadiness.Excluded("Weapon","ACHERON")
                || !ForgeReadiness.QuestIds.Contains(2937))
                throw new Exception("Wrong readiness targets");
            if(!ForgeReadiness.Excluded("Weapon","ravenous") || !ForgeReadiness.Excluded("Helm","Hearty") ||
                ForgeReadiness.Goals.Length!=19 || ForgeReadiness.BeforeUltras.Length!=17 ||
                ForgeReadiness.Goals.Any(x=>x.Id is 2937 or 9560 or 8820 or 9466) ||
                ForgeReadiness.BeforeUltras.Any(x=>x.Id is 8742 or 9172))
                throw new Exception("Non-goal counted");
            string result=ForgeReadiness.UltraStatus(ForgeReadiness.GoalResults(rows));
            if(result!="Ultra ready (17/17) / Forge 19/19")throw new Exception("Hearty affected goal "+result);
            rows.Add(rows.Single(r=>(string?)r["Name"]=="Dauntless").DeepClone());
            if(!ForgeReadiness.UltraStatus(ForgeReadiness.GoalResults(rows)).StartsWith("Ultra ready (17/17) / Forge 18/19 / After Ultras: Dauntless (unknown)"))
                throw new Exception("Duplicate Ultra reward mishandled");
            rows.Add(rows.Single(r=>(string?)r["Name"]=="Vim").DeepClone());
            if(!ForgeReadiness.UltraStatus(ForgeReadiness.GoalResults(rows)).Contains("readiness unknown"))
                throw new Exception("Duplicate requirement accepted");
            var h=rows.Single(r=>(string?)r["Name"]=="Hearty");
            if ((string?)h["Status"]!=status || (bool?)h["QuestCompleted"]!=done ||
                (int?)h["ReputationRank"]!=rank || (int?)h["RequiredRank"]!=7)
                throw new Exception("Hearty gating or scan details failed");
        }
        Console.WriteLine("Forge controls passed: 17 before Ultras, 19 after. Optional scans and duplicate checks passed.");
    }
}
