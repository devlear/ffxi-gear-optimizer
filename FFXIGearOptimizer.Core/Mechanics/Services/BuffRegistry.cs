using System;
using System.Collections.Generic;
using System.Linq;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Mechanics.Services.BuffProviders;

namespace FFXIGearOptimizer.Core.Mechanics.Services;

public static class BuffRegistry
{
    private static readonly Dictionary<string, IJobBuffProvider> BuffProviders = new(StringComparer.OrdinalIgnoreCase)
    {
        ["war"] = new WarriorBuffProvider(),
        ["mnk"] = new MonkBuffProvider(),
        ["whm"] = new WhiteMageBuffProvider(),
        ["rdm"] = new RedMageBuffProvider(),
        ["thf"] = new ThiefBuffProvider(),
        ["pld"] = new PaladinBuffProvider(),
        ["drk"] = new DarkKnightBuffProvider(),
        ["sam"] = new SamuraiBuffProvider(),
        ["nin"] = new NinjaBuffProvider(),
        ["rng"] = new RangerBuffProvider(),
        ["cor"] = new CorsairBuffProvider(),
        ["dnc"] = new DancerBuffProvider(),
        ["sch"] = new ScholarBuffProvider(),
        ["run"] = new RuneFencerBuffProvider(),
        ["blu"] = new BlueMageBuffProvider(),
        ["smn"] = new SummonerBuffProvider(),
        ["bst"] = new BeastmasterBuffProvider(),
        ["blm"] = new BlackMageBuffProvider(),
        ["drg"] = new DragoonBuffProvider(),
        ["pup"] = new PuppetmasterBuffProvider()
    };

    public static List<BuffDefinition> GetAvailableBuffs(string job, bool isMain, int level = 99)
    {
        if (!BuffProviders.TryGetValue(job, out var provider)) return new();
        return provider.GetAvailableBuffs(isMain, level).ToList();
    }

    public static IReadOnlyList<IReadOnlyList<string>> SharedSlots { get; } =
    [
        ["Warcry", "BloodRage"],
        ["Berserk", "Defender"],
        ["Hasso", "Seigan"],
        ["Innin", "Yonin"],
        ["SaberDance", "FanDance"],
        ["ClimacticFlourish", "SneakAttack"],
        ["BoostStr", "BoostDex", "BoostVit", "BoostAgi", "BoostInt", "BoostMnd", "BoostChr"],
    ];

    public static IEnumerable<string> ClearedBy(string propertyName) =>
        SharedSlots.Where(g => g.Contains(propertyName, StringComparer.OrdinalIgnoreCase))
            .SelectMany(g => g).Where(p => !string.Equals(p, propertyName, StringComparison.OrdinalIgnoreCase));

    public static readonly IReadOnlyCollection<string> AllPropertyNames =
        new HashSet<string>(
            BuffProviders.Values.SelectMany(p => p.GetAvailableBuffs(true, 99).Select(b => b.PropertyName)),
            StringComparer.OrdinalIgnoreCase
        );
}
