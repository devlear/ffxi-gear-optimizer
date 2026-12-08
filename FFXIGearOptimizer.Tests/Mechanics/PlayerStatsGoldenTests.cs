using System.Globalization;
using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Gear.Services;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Engine;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FFXIGearOptimizer.Tests.Mechanics;

/// <summary>
/// Pins the engine player's stat sheet (<see cref="EngineCalculator.ComputePlayer"/>, every <see cref="Stat"/>, the capped
/// character), bit for bit, to a snapshot taken when the app moved to the clean-room engine (step 6). Fixtures are built
/// deterministically from the real gear data. Each is computed with a setup made for it and with one setup shared by every
/// gear set of the job and buffs (as a hill-climb run shares it); both must match. Set <c>GOLDEN_WRITE</c> to a file path to
/// write a new snapshot instead of checking it.
/// </summary>
public class PlayerStatsGoldenTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly string[] Slots =
    [
        "main", "sub", "ranged", "ammo", "head", "neck", "ear1", "ear2",
        "body", "hands", "ring1", "ring2", "back", "waist", "legs", "feet",
    ];

    private static readonly (string Main, string Sub)[] Jobs =
    [
        ("WAR", "SAM"), ("SAM", "WAR"), ("DNC", "NIN"), ("NIN", "DNC"), ("WHM", "THF"),
        ("BLM", "RDM"), ("THF", "WAR"), ("RDM", "NIN"), ("COR", "NIN"), ("RUN", "BLU"),
    ];

    private const int GearSetsPerJob = 4;

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private sealed record StatEntry(string Key, string Value, long Bits);

    private sealed record FixtureEntry(string Id, List<StatEntry> Stats);

    private static (string Name, BuffState? Buffs)[] BuffVariants() =>
    [
        ("none", null),
        ("melee", new BuffState
        {
            Haste2 = true, Berserk = true, Warcry = true, Hasso = true, SaberDance = true, ClosedPosition = true,
            Innin = true, ProtectV = true, ShellV = true, Temper2 = true,
            Song1 = "Honor March", Song2 = "Valor Minuet V", Roll1 = "Chaos Roll", Geo = "Fury",
        }),
        ("support", new BuffState
        {
            Haste = true, BoostStr = true, Flurry2 = true, Focus = true, Footwork = true, Composure = true,
            Song1 = "Blade Madrigal", Song2 = "Victory March", Song3 = "Valor Minuet IV",
            Roll1 = "Samurai Roll", Roll2 = "Fighter's Roll", Roll2Value = 5, CrookedCards = true,
            Indi = "Precision", Geo = "Frailty", Entrust = "Haste", Bolster = true,
        }),
    ];

    private static Dictionary<string, GearItem?> PickSet(Dictionary<string, List<GearItem>> gear, int k)
    {
        var set = new Dictionary<string, GearItem?>();
        for (int s = 0; s < Slots.Length; s++)
        {
            var items = gear[Slots[s]];
            // A fixed, varied pattern; every fifth slot of a set is left empty.
            set[Slots[s]] = items.Count == 0 || (k + s) % 5 == 4 ? null : items[(k * 37 + s * 13 + k * s) % items.Count];
        }
        return set;
    }

    private async Task<Dictionary<string, List<GearItem>>> GearFor(string job)
    {
        var gearService = factory.Services.GetRequiredService<IGearService>();
        var bySlot = new Dictionary<string, List<GearItem>>();
        foreach (var slot in Slots)
            bySlot[slot] = (await gearService.GetEquipmentBySlot(slot, job))
                .OrderBy(i => i.Name, StringComparer.Ordinal).ThenBy(i => i.Name2, StringComparer.Ordinal).ThenBy(i => i.Id)
                .ToList();
        return bySlot;
    }

    private static List<StatEntry> Record(EnginePlayer player)
    {
        player.Stats.Should().NotBeNull(player.Error);
        return Enum.GetValues<Stat>().Select(stat =>
        {
            double value = player.Stats![stat];
            return new StatEntry(stat.ToString(), value.ToString("R", CultureInfo.InvariantCulture), BitConverter.DoubleToInt64Bits(value));
        }).ToList();
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task PlayerStats_MatchGoldenSnapshot_BitForBit()
    {
        var engine = factory.Services.GetRequiredService<EngineCalculator>();
        var variants = BuffVariants();
        var fixtures = new List<FixtureEntry>();
        var sharedFixtures = new List<FixtureEntry>();

        foreach (var (main, sub) in Jobs)
        {
            var gear = await GearFor(main);
            // One setup per buff state, shared by every gear set of the job.
            var shared = variants.Select(v => engine.CreateSetup(main, sub, v.Buffs)).ToArray();
            var sets = new List<(string Name, Dictionary<string, GearItem?> Set)> { ("empty", new Dictionary<string, GearItem?>()) };
            for (int k = 0; k < GearSetsPerJob; k++) sets.Add(($"set{k}", PickSet(gear, k)));

            foreach (var (setName, set) in sets)
            {
                string items = string.Join(",", set.Where(kv => kv.Value != null).Select(kv => $"{kv.Key}={kv.Value!.Name}"));
                for (int v = 0; v < variants.Length; v++)
                {
                    string id = $"{main}/{sub}|{setName}|{variants[v].Name}|{items}";
                    fixtures.Add(new FixtureEntry(id, Record(engine.ComputePlayer(engine.CreateSetup(main, sub, variants[v].Buffs), set))));
                    sharedFixtures.Add(new FixtureEntry(id, Record(engine.ComputePlayer(shared[v], set))));
                }
            }
        }

        string? writePath = Environment.GetEnvironmentVariable("GOLDEN_WRITE");
        if (!string.IsNullOrEmpty(writePath))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(writePath))!);
            await File.WriteAllTextAsync(writePath, JsonSerializer.Serialize(fixtures, JsonOptions));
            return;
        }

        var goldenPath = Path.Combine(AppContext.BaseDirectory, "Mechanics", "Golden", "player-stats.json");
        var golden = JsonSerializer.Deserialize<List<FixtureEntry>>(await File.ReadAllTextAsync(goldenPath))!;

        var diffs = Compare(golden, fixtures);
        diffs.Should().BeEmpty($"the player's stats must match the engine snapshot exactly:\n{string.Join("\n", diffs.Take(15))}");
        var sharedDiffs = Compare(golden, sharedFixtures);
        sharedDiffs.Should().BeEmpty($"a setup shared across gear sets must give the same stats:\n{string.Join("\n", sharedDiffs.Take(15))}");
    }

    private static List<string> Compare(List<FixtureEntry> expected, List<FixtureEntry> actual)
    {
        var diffs = new List<string>();
        if (expected.Count != actual.Count) diffs.Add($"fixture count: expected {expected.Count}, got {actual.Count}");
        for (int f = 0; f < Math.Min(expected.Count, actual.Count) && diffs.Count < 50; f++)
        {
            var e = expected[f];
            var a = actual[f];
            if (e.Id != a.Id)
            {
                diffs.Add($"fixture {f}: expected id '{e.Id}', got '{a.Id}'");
                continue;
            }
            if (e.Stats.Count != a.Stats.Count)
                diffs.Add($"{e.Id}: stat count expected {e.Stats.Count}, got {a.Stats.Count}");
            for (int i = 0; i < Math.Min(e.Stats.Count, a.Stats.Count); i++)
            {
                var es = e.Stats[i];
                var @as = a.Stats[i];
                if (es.Key != @as.Key)
                {
                    diffs.Add($"{e.Id}: stat #{i} key expected '{es.Key}', got '{@as.Key}'");
                    break;
                }
                if (es.Bits != @as.Bits)
                    diffs.Add($"{e.Id}: '{es.Key}' expected {es.Value} (0x{es.Bits:X16}), got {@as.Value} (0x{@as.Bits:X16})");
            }
        }
        return diffs;
    }
}
