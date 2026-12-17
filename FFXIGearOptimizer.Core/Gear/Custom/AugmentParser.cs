using System.Text.RegularExpressions;

namespace FFXIGearOptimizer.Core.Gear.Custom;

public static partial class AugmentParser
{
    private static readonly Dictionary<string, string> Labels = Build(new Dictionary<string, string>
    {
        ["HP"] = "HP", ["MP"] = "MP", ["STR"] = "STR", ["DEX"] = "DEX", ["VIT"] = "VIT", ["AGI"] = "AGI",
        ["INT"] = "INT", ["MND"] = "MND", ["CHR"] = "CHR",
        ["Accuracy"] = "Accuracy", ["Acc."] = "Accuracy", ["Attack"] = "Attack", ["Atk."] = "Attack",
        ["Evasion"] = "Evasion", ["Eva."] = "Evasion", ["Defense"] = "Defense", ["DEF"] = "Defense",
        ["Mag. Acc."] = "Magic Accuracy", ["Magic Accuracy"] = "Magic Accuracy",
        ["Mag. Atk. Bns."] = "Magic Attack", ["Magic Atk. Bonus"] = "Magic Attack",
        ["Mag. Dmg."] = "Magic Damage", ["Magic Damage"] = "Magic Damage",
        ["Mag. Eva."] = "Magic Evasion", ["Magic Evasion"] = "Magic Evasion",
        ["Magic Def. Bonus"] = "Magic Defense", ["Mag. Def. Bns."] = "Magic Defense",
        ["Weapon skill damage"] = "Weapon Skill Damage",
        ["Dbl. Atk."] = "DA", ["Double Atk."] = "DA", ["Triple Atk."] = "TA", ["Quad. Atk."] = "QA",
        ["Store TP"] = "Store TP", ["Crit. hit rate"] = "Crit Rate", ["Crit. hit damage"] = "Crit Damage",
        ["Damage taken"] = "DT", ["Physical damage taken"] = "PDT", ["Magic damage taken"] = "MDT",
        ["Spell interruption rate down"] = "SIRD", ["Enh. Mag. eff. dur."] = "Enhancing Magic Duration",
        ["Fast Cast"] = "Fast Cast", ["Treasure Hunter"] = "Treasure Hunter", ["Subtle Blow"] = "Subtle Blow",
        ["Haste"] = "Gear Haste", ["Dual Wield"] = "Dual Wield", ["Skillchain Bonus"] = "Skillchain Bonus",
        ["Magic burst dmg."] = "Magic Burst Damage", ["Magic burst damage"] = "Magic Burst Damage",
        ["TP Bonus"] = "TP Bonus",
        ["Phys. dmg. taken"] = "PDT", ["Magic dmg. taken"] = "MDT", ["Mag. Evasion"] = "Magic Evasion",
        ["Rng. Acc."] = "Ranged Accuracy", ["Ranged Accuracy"] = "Ranged Accuracy",
        ["Rng. Atk."] = "Ranged Attack", ["Ranged Attack"] = "Ranged Attack",
        ["Enmity"] = "Enmity", ["Snapshot"] = "Snapshot", ["Rapid Shot"] = "Rapid Shot", ["Regen"] = "Regen",
        ["Cure potency"] = "Cure Potency",
    });

    internal static IEnumerable<string> StatKeys => Labels.Values.Distinct();

    public static (Dictionary<string, double> Stats, List<string> Unread) Parse(string augments)
    {
        var stats = new Dictionary<string, double>();
        var unread = new List<string>();
        if (string.IsNullOrWhiteSpace(augments)) return (stats, unread);

        foreach (var raw in augments.Split(';'))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            if (line.Contains("Pet:", StringComparison.OrdinalIgnoreCase)) { unread.Add(line); continue; }

            var found = new List<(string Key, double Value)>();
            var ok = true;
            foreach (Match m in Token().Matches(line))
            {
                if (!Labels.TryGetValue(Normalize(m.Groups["label"].Value), out var key)) { ok = false; break; }
                found.Add((key, double.Parse(m.Groups["num"].Value.Replace(" ", ""), System.Globalization.CultureInfo.InvariantCulture)));
            }
            if (ok && Leftover().Replace(Token().Replace(line, ""), "").Length > 0) ok = false;
            if (!ok || found.Count == 0) { unread.Add(line); continue; }
            foreach (var (key, value) in found)
                stats[key] = stats.GetValueOrDefault(key) + value;
        }
        return (stats, unread);
    }

    private static Dictionary<string, string> Build(Dictionary<string, string> labels) =>
        labels.ToDictionary(kv => Normalize(kv.Key), kv => kv.Value);

    private static string Normalize(string label) =>
        new string(label.Where(c => c != '"' && !char.IsWhiteSpace(c)).ToArray()).TrimEnd('.').ToLowerInvariant();

    [GeneratedRegex(@"[\s/,]+")]
    private static partial Regex Leftover();

    [GeneratedRegex("""(?<label>"[^"]+"(?:\s*[A-Za-z][A-Za-z. ]*?)?|[A-Za-z][A-Za-z. ]*?)\s*(?<num>[+-]\s?\d+(?:\.\d+)?)%?""")]
    private static partial Regex Token();
}
