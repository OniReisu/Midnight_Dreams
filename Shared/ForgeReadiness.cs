// Shared by both inventory scanners and the prerequisite checker.
using System;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

#nullable enable

public static class ForgeReadiness
{
    // Equipment choices stay independent of the account-wide Forge goal.
    public static bool Excluded(string slot, string name) =>
        (string.Equals(slot, "Helm", StringComparison.OrdinalIgnoreCase)
            && string.Equals(name, "Hearty", StringComparison.OrdinalIgnoreCase))
        || string.Equals(slot, "Weapon", StringComparison.OrdinalIgnoreCase)
        && (string.Equals(name, "Acheron", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "Ravenous", StringComparison.OrdinalIgnoreCase));

    private static readonly (string Slot, string Name, int QuestID, string Reputation, int ReputationRank)[] ForgeEnhancements =
    {
        ("Weapon", "Awe", 2937, "", 0),
        ("Weapon", "Forge", 8738, "", 0),
        ("Weapon", "Lacerate", 8739, "", 0),
        ("Weapon", "Smite", 8740, "", 0),
        ("Weapon", "Valiance", 8741, "", 0),
        ("Weapon", "Arcana's Concerto", 8742, "", 0),
        ("Cape", "Absolution", 8743, "", 0),
        ("Cape", "Vainglory", 8744, "", 0),
        ("Cape", "Avarice", 8745, "", 0),
        ("Cape", "Forge", 8758, "", 0),
        ("Weapon", "Elysium", 8821, "", 0),
        ("Cape", "Penitence", 8822, "", 0),
        ("Cape", "Lament", 8823, "", 0),
        ("Helm", "Vim", 8824, "", 0),
        ("Helm", "Examen", 8825, "", 0),
        ("Helm", "Anima", 8826, "", 0),
        ("Helm", "Pneuma", 8827, "", 0),
        ("Helm", "Forge", 8828, "", 0),
        ("Weapon", "Praxis", 9171, "", 0),
        ("Weapon", "Dauntless", 9172, "", 0),
        ("Helm", "Hearty", 9466, "Grimskull Trolling", 7),
        ("Weapon", "Ravenous", 9560, "", 0),
    };

    public static int[] QuestIds => ForgeEnhancements.Select(x => x.QuestID).Distinct().ToArray();

    // Inventory scans can record optional equipment. Only the goals below affect progress.
    public static readonly (string Slot,string Name,int Id,string Label)[] Goals =
        ForgeEnhancements.Where(x => x.QuestID != 2937 && !Excluded(x.Slot,x.Name))
            .Select(x => (x.Slot,x.Name,x.QuestID,x.Name=="Forge" ? "Forge "+x.Slot : x.Name)).ToArray();

    // Ultra rewards count toward completion, never toward entry or helper eligibility.
    public static readonly (string Slot,string Name,int Id,string Label)[] BeforeUltras =
        Goals.Where(x=>x.Id is not (8742 or 9172)).ToArray();

    public static string UltraStatus(IReadOnlyDictionary<string,string> results)
    {
        bool Unknown(string label)=>!results.TryGetValue(label,out var value) ||
            string.IsNullOrWhiteSpace(value) || value.StartsWith("Unknown",StringComparison.OrdinalIgnoreCase);
        if(BeforeUltras.Any(x=>Unknown(x.Label)))
            return "Ultra readiness unknown (incomplete scan)";
        var missing=BeforeUltras.Where(x=>results[x.Label]!="Unlocked").Select(x=>x.Label).ToArray();
        int total=BeforeUltras.Length;
        string entry=missing.Length==0 ? $"Ultra ready ({total}/{total})"
            : $"Ultra prep ({total-missing.Length}/{total}) - missing "+string.Join(", ",missing);
        var rewards=Goals.Except(BeforeUltras).Where(x=>Unknown(x.Label) || results[x.Label]!="Unlocked")
            .Select(x=>x.Label+(Unknown(x.Label)?" (unknown)":"")).ToArray();
        int confirmed=Goals.Length-missing.Length-rewards.Length;
        return entry+$" / Forge {confirmed}/{Goals.Length}"+(rewards.Length==0?"":" / After Ultras: "+string.Join(", ",rewards));
    }

    public static Dictionary<string,string> GoalResults(JArray rows)
    {
        var result=new Dictionary<string,string>();
        foreach(var goal in Goals)
        {
            var matches=rows.OfType<JObject>().Where(r=>r["QuestID"]?.ToString()==goal.Id.ToString()).ToArray();
            string? state=matches.Length==1 ? (string?)matches[0]["Status"] : null;
            result[goal.Label]=state is "Unlocked" or "Locked" ? state : "Unknown";
        }
        return result;
    }

    public static JArray Scan(Func<int, bool?> completed, Func<string, int?> rankOf)
    {
        var rows = new JArray();
        foreach (var item in ForgeEnhancements)
        {
            bool? done = null;
            try { done = completed(item.QuestID); }
            catch (Exception) { /* Leave an unavailable check unknown. */ }
            var row = new JObject
            {
                ["Name"] = item.Name,
                ["Slot"] = item.Slot,
                ["QuestID"] = item.QuestID,
                ["QuestCompleted"] = done,
            };
            bool? meetsRank = true;
            if (item.Reputation.Length > 0)
            {
                int? rank = null;
                try { rank = rankOf(item.Reputation); }
                catch (Exception) { /* Preserve the separate quest result. */ }
                row["Reputation"] = item.Reputation;
                row["ReputationRank"] = rank;
                row["RequiredRank"] = item.ReputationRank;
                meetsRank = rank.HasValue ? rank.Value >= item.ReputationRank : (bool?)null;
            }
            row["Status"] = (done & meetsRank) switch
            {
                true => "Unlocked",
                false => "Locked",
                null => "Unknown",
            };
            rows.Add(row);
        }
        return rows;
    }
}
