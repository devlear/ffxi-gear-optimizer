using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.GearSwap.Models;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.GearSwap.Services;

/// <summary>Resolves parsed GearSwap items against the gear database and totals each set's stats.</summary>
public sealed class GearSwapImportService(IGearService gearService)
{
    public async Task ResolveStatsAsync(GearSwapFile file)
    {
        var allGear = await gearService.GetAllEquipment();
        var lookup = new Dictionary<string, GearItem>(StringComparer.OrdinalIgnoreCase);
        foreach (var g in allGear)
        {
            lookup.TryAdd(g.Name, g);
            foreach (var alias in g.Aliases ?? [])
                lookup.TryAdd(alias, g);
        }

        foreach (var set in file.Sets)
        {
            var totals = new Dictionary<string, int>();
            foreach (var (_, slotItem) in set.Slots)
            {
                if (slotItem == null) continue;
                if (!lookup.TryGetValue(slotItem.ItemName, out var gear)) continue;
                slotItem.FoundInDatabase = true;
                AddStats(totals, gear);
            }
            set.StatTotals = totals.Where(kv => kv.Value != 0).ToDictionary(kv => kv.Key, kv => kv.Value);
        }
    }

    private static void AddStats(Dictionary<string, int> totals, GearItem g)
    {
        void Add(string k, int v) { if (v != 0) totals[k] = totals.GetValueOrDefault(k) + v; }
        Add("HP", g.HP); Add("MP", g.MP);
        Add("STR", g.STR); Add("DEX", g.DEX); Add("VIT", g.VIT);
        Add("AGI", g.AGI); Add("INT", g.INT); Add("MND", g.MND); Add("CHR", g.CHR);
        Add("Attack", g.Attack); Add("Accuracy", g.Accuracy);
        Add("Magic Accuracy", g.MagicAccuracy); Add("Magic Attack", g.MagicAttack);
        Add("Defense", g.Defense); Add("Evasion", g.Evasion);
        Add("PDT", g.PDT); Add("MDT", g.MDT); Add("DT", g.DT);
        Add("Gear Haste", g.Haste); Add("Dual Wield", g.DualWield); Add("Store TP", g.StoreTP);
        Add("DA", g.DoubleAttack); Add("TA", g.TripleAttack); Add("QA", g.QuadrupleAttack);
        Add("Crit Rate", g.CriticalHitRate); Add("Crit Damage", g.CriticalHitDamage);
        Add("Weapon Skill Damage", g.WeaponSkillDamage); Add("DMG", g.DMG);
    }
}
