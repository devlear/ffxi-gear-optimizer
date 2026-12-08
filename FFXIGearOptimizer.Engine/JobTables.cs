using System.Text.Json;

namespace FFXIGearOptimizer.Engine;

/// <summary>Trait effects spec 01 reads (§5.2). Keyed by the traits.json <c>id</c>.</summary>
internal enum TraitStat
{
    AccuracyFlat, AttackFlat, DefenseFlat, EvasionFlat, MagicAccuracy, MagicAttackBonus, MagicDefenseBonus, MagicEvasion,
    DoubleAttack, TripleAttack, DualWield, StoreTP, CritDamage, FastCast, SubtleBlow, MaxHP, MaxMP,
    ConserveMP, ConserveTP, MagicBurstBonus, Zanshin, KickAttacks, Counter, RapidShot, Snapshot, TrueShot, Daken,
    // erratum E4
    SkillchainBonus, Recycle, Refresh, Regen,
    // special-cased
    MartialArts, Smite, Fencer, DamageLimit,
}

/// <summary>Gift, job point and merit bonuses spec 01 reads (§3.3, §3.4).</summary>
internal enum Bonus
{
    AccuracyFlat, RangedAccuracyFlat, AttackFlat, DefenseFlat, EvasionFlat,
    MagicAccuracy, MagicAttackBonus, MagicDefenseBonus, MagicEvasion, MagicDamage, MagicBurstBonus,
    FencerTP, CritRate, CritDamage, WeaponSkillDamage, StoreTP, TripleAttack, SkillchainBonus,
    Counter, CurePotency, ConserveTP, TrueShot, Zanshin,
}

internal sealed class TraitDef
{
    public required string Id { get; init; }
    public required TraitStat Stat { get; init; }
    /// <summary>tier → value (numerator for frac256 units, base delay for Martial Arts, TP Bonus for Fencer).</summary>
    public required Dictionary<int, double> Values { get; init; }
    /// <summary>Fencer only: tier → crit rate.</summary>
    public Dictionary<int, double> Crit { get; init; } = [];
    /// <summary>job → grant; BLU grants that need set spells are dropped at load (spec 01 §8 A17).</summary>
    public required Dictionary<Job, TraitGrant> Grants { get; init; }
}

internal sealed record TraitGrant((int Tier, int Level)[] Levels, (int Tier, int JobPoints)[] JobPointGifts);

internal sealed record GiftEntry(int Cost, Bonus? Bonus, Skill? Skill, double Value);

internal sealed record PassiveJobPoint(int Category, Bonus Bonus, double PerLevel);

internal sealed class SkillCap
{
    public required int Cap99 { get; init; }
    public required int Cap49 { get; init; }
    public required string Rank { get; init; }
    /// <summary>Index = level (1–99); null when the Skill Caps page has no column for this skill.</summary>
    public int[]? ByLevel { get; init; }
}

/// <summary>The job tables: base stats (data/), traits, skill caps and gifts (rebuilt data).</summary>
internal sealed class JobTables
{
    public readonly int[][] Base = new int[JobInfo.Count][];
    public readonly int[][] SubBonus = new int[JobInfo.Count][];
    public readonly Dictionary<Skill, SkillCap>[] Skills = new Dictionary<Skill, SkillCap>[JobInfo.Count];
    /// <summary>rank → cap by level (index 1–99), from skill_rank_caps.json ([Category:Combat Skills] "Skill Caps").</summary>
    public readonly Dictionary<string, int[]> RankTables = new(StringComparer.Ordinal);
    public readonly List<TraitDef> Traits = [];
    public readonly List<GiftEntry>[] Gifts = new List<GiftEntry>[JobInfo.Count];
    public readonly List<PassiveJobPoint>[] PassiveJobPoints = new List<PassiveJobPoint>[JobInfo.Count];
    /// <summary>Spec 09 §3.2: the job's <c>EnspellDamage</c> gifts as (cost, value); not a spec 01 stat.</summary>
    public readonly List<(int Cost, int Value)>[] EnspellGifts = new List<(int, int)>[JobInfo.Count];
    /// <summary>Spec 01 erratum E17: index of NIN's "Elemental Ninjutsu Effect" job point category, or −1 if absent.</summary>
    public int NinElementalNinjutsuCategory { get; private set; } = -1;

    private static readonly string[] AttributeNames = ["STR", "DEX", "VIT", "AGI", "INT", "MND", "CHR"];

    public static JobTables Load(string gearDataDirectory, string rebuiltDataDirectory) =>
        Load(FileSources.Directory(gearDataDirectory), FileSources.Directory(rebuiltDataDirectory));

    /// <summary>Spec 10: job_base_stats.json from the gear set; skill_rank_caps, skill_caps, traits and job_gifts from the rebuilt set.</summary>
    public static JobTables Load(Func<string, string?> gear, Func<string, string?> rebuilt)
    {
        var t = new JobTables();
        t.LoadBaseStats(FileSources.Require(gear, GameData.GearSet, "job_base_stats.json"));
        t.LoadRankCaps(FileSources.Require(rebuilt, GameData.RebuiltSet, "skill_rank_caps.json"));
        t.LoadSkillCaps(FileSources.Require(rebuilt, GameData.RebuiltSet, "skill_caps.json"));
        t.LoadTraits(FileSources.Require(rebuilt, GameData.RebuiltSet, "traits.json"));
        t.LoadGifts(FileSources.Require(rebuilt, GameData.RebuiltSet, "job_gifts.json"));
        return t;
    }

    private static JsonDocument Read(string json) => JsonDocument.Parse(json);

    private void LoadBaseStats(string json)
    {
        using var doc = Read(json);
        foreach (var job in Enum.GetValues<Job>())
        {
            var j = doc.RootElement.GetProperty(job.ToString().ToLowerInvariant());
            Base[(int)job] = AttributeNames.Select(a => j.GetProperty("base").GetProperty(a).GetInt32()).ToArray();
            SubBonus[(int)job] = AttributeNames.Select(a => j.GetProperty("sub_bonus").GetProperty(a).GetInt32()).ToArray();
        }
    }

    private void LoadSkillCaps(string json)
    {
        using var doc = Read(json);
        foreach (var job in Enum.GetValues<Job>())
        {
            var map = new Dictionary<Skill, SkillCap>();
            Skills[(int)job] = map;
            foreach (var p in doc.RootElement.GetProperty(job.Abbreviation()).EnumerateObject())
            {
                if (!SkillInfo.TryFromCapName(p.Name, out var skill)) continue; // automaton skills
                var v = p.Value;
                if (v.GetProperty("cap99").ValueKind != JsonValueKind.Number) continue;
                int[]? byLevel = null;
                if (v.TryGetProperty("byLevel", out var bl) && bl.ValueKind == JsonValueKind.Array)
                {
                    byLevel = new int[100];
                    foreach (var e in bl.EnumerateArray())
                        byLevel[e.GetProperty("level").GetInt32()] = e.GetProperty("cap").GetInt32();
                }
                var cap = new SkillCap
                {
                    Cap99 = v.GetProperty("cap99").GetInt32(),
                    Cap49 = v.TryGetProperty("cap49", out var c49) && c49.ValueKind == JsonValueKind.Number ? c49.GetInt32() : 0,
                    Rank = v.TryGetProperty("rank", out var r) ? r.GetString() ?? "" : "",
                    ByLevel = byLevel,
                };
                map[skill] = cap;
                if (byLevel is null && !RankTables.ContainsKey(cap.Rank))
                    throw new InvalidDataException($"skill_caps.json: {job} {p.Name} has no byLevel and rank '{cap.Rank}' is not in skill_rank_caps.json.");
            }
        }
    }

    private void LoadRankCaps(string json)
    {
        using var doc = Read(json);
        foreach (var rank in doc.RootElement.GetProperty("ranks").EnumerateObject())
        {
            var table = new int[100];
            foreach (var e in rank.Value.GetProperty("byLevel").EnumerateArray())
                table[e.GetProperty("level").GetInt32()] = e.GetProperty("cap").GetInt32();
            for (int l = 1; l <= 99; l++)
                if (table[l] <= 0) throw new InvalidDataException($"skill_rank_caps.json: rank {rank.Name} has no level {l}.");
            RankTables[rank.Name] = table;
        }
    }

    /// <summary>
    /// cap(job, s, level) for a sub job (spec 01 §4.3, erratum E5): the job's Skill Caps column when it exists,
    /// otherwise the rank's row of the single [Category:Combat Skills] table (used for magic skills too).
    /// </summary>
    public int SubSkillCap(Job job, Skill skill, int level)
    {
        if (!Skills[(int)job].TryGetValue(skill, out var cap)) return 0;
        if (level >= 99) return cap.Cap99;
        if (cap.ByLevel is not null) return cap.ByLevel[level];
        return RankTables[cap.Rank][level];
    }

    private static TraitStat? TraitStatOf(string id) => id switch
    {
        "AccuracyBonus" => TraitStat.AccuracyFlat, "AttackBonus" => TraitStat.AttackFlat,
        "DefenseBonus" => TraitStat.DefenseFlat, "EvasionBonus" => TraitStat.EvasionFlat,
        "MagicAccuracyBonus" => TraitStat.MagicAccuracy, "MagicAttackBonus" => TraitStat.MagicAttackBonus,
        "MagicDefenseBonus" => TraitStat.MagicDefenseBonus, "MagicEvasionBonus" => TraitStat.MagicEvasion,
        "DoubleAttack" => TraitStat.DoubleAttack, "TripleAttack" => TraitStat.TripleAttack, "DualWield" => TraitStat.DualWield,
        "StoreTP" => TraitStat.StoreTP, "CritAtkBonus" => TraitStat.CritDamage, "FastCast" => TraitStat.FastCast,
        "SubtleBlow" => TraitStat.SubtleBlow, "MaxHPBoost" => TraitStat.MaxHP, "MaxMPBoost" => TraitStat.MaxMP,
        "ConserveMP" => TraitStat.ConserveMP, "ConserveTP" => TraitStat.ConserveTP, "MagBurstBonus" => TraitStat.MagicBurstBonus,
        "Zanshin" => TraitStat.Zanshin, "KickAttacks" => TraitStat.KickAttacks, "Counter" => TraitStat.Counter,
        "RapidShot" => TraitStat.RapidShot, "Snapshot" => TraitStat.Snapshot, "TrueShot" => TraitStat.TrueShot,
        "Daken" => TraitStat.Daken, "MartialArts" => TraitStat.MartialArts, "Smite" => TraitStat.Smite,
        "Fencer" => TraitStat.Fencer, "DamageLimit" => TraitStat.DamageLimit,
        "SkillchainBonus" => TraitStat.SkillchainBonus, "Recycle" => TraitStat.Recycle,
        "AutoRefresh" => TraitStat.Refresh, "AutoRegen" => TraitStat.Regen,
        _ => null, // not read by spec 01 (§4 formulas take these from gifts or not at all)
    };

    private void LoadTraits(string json)
    {
        using var doc = Read(json);
        foreach (var tr in doc.RootElement.GetProperty("traits").EnumerateArray())
        {
            var id = tr.GetProperty("id").GetString() ?? "";
            if (TraitStatOf(id) is not { } stat) continue;
            var values = new Dictionary<int, double>();
            var crit = new Dictionary<int, double>();
            foreach (var tier in tr.GetProperty("tiers").EnumerateArray())
            {
                int n = tier.GetProperty("tier").GetInt32();
                var v = tier.GetProperty("value");
                switch (v.ValueKind)
                {
                    case JsonValueKind.Number: values[n] = v.GetDouble(); break;
                    case JsonValueKind.Object when v.TryGetProperty("num", out var num): values[n] = num.GetDouble(); break;
                    case JsonValueKind.Object when v.TryGetProperty("TPBonus", out var tp):
                        values[n] = tp.GetDouble();
                        crit[n] = v.TryGetProperty("CriticalHitRate", out var c) ? c.GetDouble() : 0;
                        break;
                    // null: a gap in the data (BG Wiki placeholder); that tier is unusable.
                }
            }
            var grants = new Dictionary<Job, TraitGrant>();
            foreach (var g in tr.GetProperty("grants").EnumerateArray())
            {
                if (g.TryGetProperty("requiresSetSpells", out var rs) && rs.ValueKind == JsonValueKind.True) continue;
                if (!JobInfo.TryParse(g.GetProperty("job").GetString() ?? "", out var job)) continue;
                var levels = g.GetProperty("levels").EnumerateArray()
                    .Select(l => (l.GetProperty("tier").GetInt32(), l.GetProperty("level").GetInt32())).ToArray();
                var jp = g.TryGetProperty("jobPointGift", out var jpg) && jpg.ValueKind == JsonValueKind.Array
                    ? jpg.EnumerateArray().Select(l => (l.GetProperty("tier").GetInt32(), l.GetProperty("jobPoints").GetInt32())).ToArray()
                    : [];
                if (TraitJobPointTiersDeliveredByGifts.Contains((id, job))) jp = [];
                grants[job] = new TraitGrant(levels, jp);
            }
            if (stat == TraitStat.Fencer)
                for (int t = 1; t <= 8; t++)
                    if (!values.ContainsKey(t) || !crit.ContainsKey(t))
                        throw new InvalidDataException($"traits.json: Fencer tier {t} has no value.");
            Traits.Add(new TraitDef { Id = id, Stat = stat, Values = values, Crit = crit, Grants = grants });
        }
    }

    private static Bonus? BonusOf(string stat) => stat switch
    {
        "AccuracyFlat" => Bonus.AccuracyFlat, "RangedAccuracyFlat" => Bonus.RangedAccuracyFlat,
        "AttackFlat" => Bonus.AttackFlat, "DefenseFlat" => Bonus.DefenseFlat, "EvasionFlat" => Bonus.EvasionFlat,
        "MagicAccuracy" => Bonus.MagicAccuracy, "MagicAttackBonus" => Bonus.MagicAttackBonus,
        "MagicDefenseBonus" => Bonus.MagicDefenseBonus, "MagicEvasion" => Bonus.MagicEvasion,
        "MagicDamage" => Bonus.MagicDamage, "MagicBurstBonus" => Bonus.MagicBurstBonus,
        "CriticalHitRate" => Bonus.CritRate, "CriticalHitDamage" => Bonus.CritDamage,
        "WeaponSkillDamage" => Bonus.WeaponSkillDamage, "StoreTP" => Bonus.StoreTP, "TripleAttack" => Bonus.TripleAttack,
        "SkillchainBonus" => Bonus.SkillchainBonus, "Counter" => Bonus.Counter, "CurePotency" => Bonus.CurePotency,
        "ConserveTP" => Bonus.ConserveTP, "TrueShot" => Bonus.TrueShot, "ZanshinRate" => Bonus.Zanshin,
        // TPBonus is handled by name (Fencer gifts only). TripleShot/DoubleShot JP are ability-conditional (E6).
        _ => null, // CounterDamage, EnspellDamage, RangedCriticalHitDamage: not spec-01 outputs
    };

    // Erratum E2: a bonus that BG Wiki lists both as gifts and as trait job point tiers is counted once.
    // MNK Counter: the trait's JP tiers III–VI (12 → 22) are the four Counter gifts, so the gifts are skipped.
    private static readonly HashSet<(Job, string)> GiftsDeliveredByTraitTiers = [(Job.Mnk, "Counter")];
    // SAM Zanshin: the trait's 1805-JP "tier" (60%) is trait V (50%) plus the four Zanshin gifts (2/2/3/3), so the
    // trait's JP tier is dropped and the gifts are applied by cost.
    private static readonly HashSet<(string, Job)> TraitJobPointTiersDeliveredByGifts = [("Zanshin", Job.Sam)];

    private void LoadGifts(string json)
    {
        using var doc = Read(json);
        foreach (var job in Enum.GetValues<Job>())
        {
            var j = doc.RootElement.GetProperty(job.Abbreviation());
            var gifts = new List<GiftEntry>();
            var enspell = new List<(int, int)>();
            foreach (var g in j.GetProperty("gifts").EnumerateArray())
            {
                if (g.TryGetProperty("category", out var cat) && cat.ValueKind == JsonValueKind.String) continue;
                if (!g.TryGetProperty("stat", out var st) || st.ValueKind != JsonValueKind.String) continue;
                if (!g.TryGetProperty("value", out var val) || val.ValueKind != JsonValueKind.Number) continue;
                var stat = st.GetString()!;
                int cost = g.GetProperty("cost").GetInt32();
                if (stat == "EnspellDamage") { enspell.Add((cost, val.GetInt32())); continue; }

                if (GiftsDeliveredByTraitTiers.Contains((job, stat))) continue;
                string text = (g.TryGetProperty("gift", out var gn) ? gn.GetString() : "") + " "
                              + (g.TryGetProperty("description", out var gd) ? gd.GetString() : "");

                if (stat == "TPBonus")
                {
                    // WAR/BST 'Fencer Effect' gifts: TP Bonus that applies only while Fencer is active (§4.9).
                    if (text.Contains("Fencer", StringComparison.OrdinalIgnoreCase))
                        gifts.Add(new GiftEntry(cost, Bonus.FencerTP, null, val.GetDouble()));
                    continue;
                }
                // Erratum E6: PLD "Increases amount healed by Cure spells by 50" is flat HP, not percent Cure Potency.
                if (stat == "CurePotency" && text.Contains("amount healed", StringComparison.OrdinalIgnoreCase)) continue;

                if (stat.StartsWith("Skill:", StringComparison.Ordinal))
                {
                    if (SkillInfo.TryFromGiftName(stat["Skill:".Length..], out var skill))
                        gifts.Add(new GiftEntry(cost, null, skill, val.GetDouble()));
                }
                else if (BonusOf(stat) is { } bonus)
                    gifts.Add(new GiftEntry(cost, bonus, null, val.GetDouble()));
            }
            Gifts[(int)job] = gifts;
            EnspellGifts[(int)job] = enspell;

            var all = j.GetProperty("allJobPointCategories").EnumerateArray()
                .Select(c => c.GetProperty("category").GetString() ?? "").ToList();
            var passive = new List<PassiveJobPoint>();
            foreach (var p in j.GetProperty("passiveJobPointCategories").EnumerateArray())
            {
                if (!p.TryGetProperty("stat", out var st) || st.ValueKind != JsonValueKind.String) continue;
                if (BonusOf(st.GetString()!) is not { } bonus) continue;
                int index = all.IndexOf(p.GetProperty("category").GetString() ?? "");
                if (index < 0) continue;
                passive.Add(new PassiveJobPoint(index, bonus, p.GetProperty("perLevel").GetDouble()));
            }
            PassiveJobPoints[(int)job] = passive;
            if (job == Job.Nin) NinElementalNinjutsuCategory = all.IndexOf("Elemental Ninjutsu Effect");
        }
    }
}
