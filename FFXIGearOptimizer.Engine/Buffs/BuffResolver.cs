using System.Collections.Frozen;

namespace FFXIGearOptimizer.Engine.Buffs;

/// <summary>Turns a <see cref="BuffSelection"/> into <see cref="BuffEffects"/> (spec 02 §3–§4), validating it (§2.8).</summary>
public sealed class BuffResolver
{
    private readonly BuffData _data;

    public BuffResolver(BuffData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        _data = data;
    }

    /// <summary>Validates the selection (§2.8) and applies §3 (effects) and §4 (stacking).</summary>
    public BuffEffects Resolve(BuffSelection selection)
    {
        ArgumentNullException.ThrowIfNull(selection);
        if (selection.IsEmpty) return BuffEffects.None;

        var acc = new Accumulator();
        if (selection.Songs.Count + selection.Rolls.Count > 12)
            throw new ArgumentException("At most 12 songs and rolls in total (shared slots).", nameof(selection.Songs));

        ResolveSongs(selection.Songs, acc);
        ResolveRolls(selection.Rolls, acc);
        ResolveGeomancy(selection.Geomancy, acc);
        ResolveWhiteMagic(selection, acc);
        ResolveStorm(selection.Storm, acc);
        ResolveFood(selection.Food, acc);
        ResolveJobAbilities(selection.JobAbilities, acc);
        return acc.Build();
    }

    // ---------------------------------------------------------------- §3.1 songs

    private void ResolveSongs(IReadOnlyList<SongBuff> songs, Accumulator acc)
    {
        // §4 item 1: different songs stack; the same song twice applies only the higher potency.
        var best = new Dictionary<SongId, decimal[]>();
        for (int i = 0; i < songs.Count; i++)
        {
            var s = songs[i] ?? throw new ArgumentException("Null song.", $"Songs[{i}]");
            if (!_data.Songs.TryGetValue(s.Song, out var def)) throw new ArgumentException($"Unknown song {s.Song}.", $"Songs[{i}].Song");
            Range(s.SongBonus, 0, def.SongPlusMax, $"Songs[{i}].SongBonus");
            Defined(s.Enhancer, $"Songs[{i}].Enhancer");
            Range(s.MeritLevels, 0, 5, $"Songs[{i}].MeritLevels");
            Range(s.JobPointLevels, 0, 20, $"Songs[{i}].JobPointLevels");

            var potencies = def.Effects.Select(e => SongPotency(def, e, s)).ToArray();
            if (!best.TryGetValue(s.Song, out var prev) || potencies[0] > prev[0]) best[s.Song] = potencies;
        }
        foreach (var (id, potencies) in best)
        {
            var def = _data.Songs[id];
            for (int k = 0; k < def.Effects.Length; k++) acc.AddFlatOrHaste(def.Effects[k].Target, potencies[k]);
        }
    }

    private static decimal SongPotency(SongDef def, SongEffectDef e, SongBuff s)
    {
        int n = s.SongBonus;
        if (def.ExactPotency)
        {
            // Erratum B9 (Aria of Passion): capPotency × (10 + Song+)/10 kept exact (B7); no merits or job points;
            // Soul Voice ×2 and Marcato ×1.5 also without flooring.
            decimal x = n < e.Table.Length ? e.Table[n] : def.PercentRule ? e.CapPotency * (10m + n) / 10m : e.CapPotency + n;
            return s.Enhancer switch
            {
                SongEnhancer.SoulVoice => 2 * x,
                SongEnhancer.Marcato => x * 1.5m,
                _ => x,
            };
        }
        int p = n < e.Table.Length
            ? e.Table[n]
            : def.PercentRule ? e.CapPotency * (10 + n) / 10 : e.CapPotency + n;   // §3.1 step 1 fallback
        p += s.MeritLevels * def.MeritPerLevel + s.JobPointLevels * def.JobPointPerLevel; // zero per level where none
        return s.Enhancer switch
        {
            SongEnhancer.SoulVoice => 2 * p,
            SongEnhancer.Marcato => p * 3 / 2, // floor (p ≥ 0); for March haste the unit is /1024
            _ => p,
        };
    }

    // ---------------------------------------------------------------- §3.2 rolls

    private void ResolveRolls(IReadOnlyList<RollBuff> rolls, Accumulator acc)
    {
        // §3.2.3: the same roll twice applies only the one with the higher final value.
        var best = new Dictionary<RollId, int[]>();
        for (int i = 0; i < rolls.Count; i++)
        {
            var r = rolls[i] ?? throw new ArgumentException("Null roll.", $"Rolls[{i}]");
            if (!_data.Rolls.TryGetValue(r.Roll, out var def)) throw new ArgumentException($"Unknown roll {r.Roll}.", $"Rolls[{i}].Roll");
            if (!r.Busted) Range(r.Number, 1, 11, $"Rolls[{i}].Number");
            Range(r.RollBonus, 0, 8, $"Rolls[{i}].RollBonus");
            Range(r.CorsairLevel, 1, 99, $"Rolls[{i}].CorsairLevel");

            var values = def.Stats.Select(st => RollValue(st, r)).ToArray();
            // Erratum B2: the stronger value wins (the more negative one for Choral Roll).
            bool stronger = !best.TryGetValue(r.Roll, out var prev)
                            || (def.NegativeIsBetter ? values[0] < prev[0] : values[0] > prev[0]);
            if (stronger) best[r.Roll] = values;
        }
        foreach (var (id, values) in best)
        {
            var def = _data.Rolls[id];
            for (int k = 0; k < def.Stats.Length; k++)
            {
                var t = def.Stats[k].Target;
                if (t.Target == BuffTarget.MeleeDelayReduction) acc.BlitzerDelay += values[k];
                else if (def.Frac1024) acc.AddPercent(t.Stat, values[k] / 1024m);
                else acc.AddFlatOrHaste(t, values[k]);
            }
        }
    }

    private static int RollValue(RollStatDef st, RollBuff r)
    {
        int v = r.Busted
            ? st.Values[0]                                                           // §8 A5: Roll+ and job bonus not added
            : st.Values[r.Number] + r.RollBonus * st.RollPlus + (r.JobBonus ? st.JobBonus : 0);
        if (r.CrookedCards) v = v * 6 / 5;                                           // toward zero (C# int division)
        if (r.CorsairLevel < 99) v = v * r.CorsairLevel / 99;                        // §8 A6: target level 99
        return v;
    }

    // ---------------------------------------------------------------- §3.3 geomancy

    private void ResolveGeomancy(IReadOnlyList<GeoBuff> geo, Accumulator acc)
    {
        // §4 item 4: the same spell from several sources applies only the highest potency (after enhancers).
        var best = new Dictionary<GeoSpell, int>();
        for (int i = 0; i < geo.Count; i++)
        {
            var g = geo[i] ?? throw new ArgumentException("Null geomancy entry.", $"Geomancy[{i}]");
            if (!_data.Geomancy.TryGetValue(g.Spell, out var def)) throw new ArgumentException($"Unknown spell {g.Spell}.", $"Geomancy[{i}].Spell");
            Defined(g.Source, $"Geomancy[{i}].Source");
            Defined(g.Enhancer, $"Geomancy[{i}].Enhancer");
            Range(g.GeomancyBonus, 0, 10, $"Geomancy[{i}].GeomancyBonus");
            bool allowed = g.Source switch
            {
                GeoSource.EntrustedIndi => g.Enhancer == GeoEnhancer.None,
                GeoSource.Indi => g.Enhancer is GeoEnhancer.None or GeoEnhancer.Bolster,
                _ => true,
            };
            if (!allowed) throw new ArgumentException($"{g.Enhancer} does not apply to {g.Source}.", $"Geomancy[{i}].Enhancer");

            int bonus = g.Source == GeoSource.EntrustedIndi ? 0 : g.GeomancyBonus;
            int p = def.MaxPotency + bonus * def.PerGeomancyPlus;
            p = g.Enhancer switch
            {
                GeoEnhancer.Bolster => 2 * p,
                GeoEnhancer.BlazeOfGlory => p * 3 / 2,
                GeoEnhancer.EclipticAttrition => p * 5 / 4,
                GeoEnhancer.BlazeAndEcliptic => p * 7 / 4,
                _ => p,
            };
            if (!best.TryGetValue(g.Spell, out var prev) || p > prev) best[g.Spell] = p;
        }
        foreach (var (id, p) in best)
        {
            var def = _data.Geomancy[id];
            foreach (var t in def.Stats)
            {
                if (t.Target == BuffTarget.MagicHaste) acc.MagicHaste += p * 1024 / 1000;  // §8 A3, p in tenths of a %
                else if (def.TenthsOfPercent) acc.AddPercent(t.Stat, p / 1000m);
                else acc.AddFlat(t.Stat, p);
            }
        }
    }

    // ---------------------------------------------------------------- §3.4 white/red mage, §3.5 storms, §3.6 food

    private void ResolveWhiteMagic(BuffSelection s, Accumulator acc)
    {
        Defined(s.Haste, nameof(s.Haste));
        acc.MagicHaste += s.Haste switch
        {
            HasteSpell.Haste => _data.Haste1024,
            HasteSpell.HasteII => _data.HasteII1024,
            _ => 0,
        };
        CheckBoost(s.Boost, nameof(s.Boost));
        CheckBoost(s.Gain, nameof(s.Gain));
        // §4 item 7: Boost and Gain on the same stat do not stack; the larger applies.
        if (s.Boost is { } b && s.Gain is { } g && b.Stat == g.Stat)
            acc.AddFlat(ToBuffStat(b.Stat), Math.Max(b.Potency, g.Potency));
        else
        {
            if (s.Boost is { } b2) acc.AddFlat(ToBuffStat(b2.Stat), b2.Potency);
            if (s.Gain is { } g2) acc.AddFlat(ToBuffStat(g2.Stat), g2.Potency);
        }
    }

    private void CheckBoost(StatBoost? boost, string field)
    {
        if (boost is null) return;
        Defined(boost.Stat, field + ".Stat");
        Range(boost.Potency, _data.BoostMin, _data.BoostMax, field + ".Potency");
    }

    private void ResolveStorm(StormBuff? storm, Accumulator acc)
    {
        if (storm is null) return;
        Defined(storm.Element, "Storm.Element");
        if (storm.StormsurgeMerits == 0) return;
        var def = _data.Storms[storm.Element];
        if (!def.Bonus.TryGetValue(storm.StormsurgeMerits, out int bonus))
            throw new ArgumentException($"Stormsurge merits must be 0, 1, 4 or 5 (BG Wiki gives no values for {storm.StormsurgeMerits}).",
                "Storm.StormsurgeMerits");
        foreach (var stat in def.Stats) acc.AddFlat(stat, bonus);
    }

    private void ResolveFood(string? food, Accumulator acc)
    {
        if (food is null) return;
        if (!_data.Foods.TryGetValue(food, out var def)) throw new ArgumentException($"Unknown food '{food}'.", "Food");
        foreach (var (stat, value) in def.Flat) acc.AddFlat(stat, value);
        acc.Foods.AddRange(def.Percent);
    }

    // ---------------------------------------------------------------- §3.7 job abilities

    private static void ResolveJobAbilities(IReadOnlyList<JobAbilityBuff> abilities, Accumulator acc)
    {
        var byId = new Dictionary<JobAbility, JobAbilityBuff>();
        for (int i = 0; i < abilities.Count; i++)
        {
            var a = abilities[i] ?? throw new ArgumentException("Null job ability.", $"JobAbilities[{i}]");
            string f = $"JobAbilities[{i}]";
            Defined(a.Ability, f + ".Ability");
            Range(a.Level, 1, 99, f + ".Level");
            Range(a.JobPointLevels, 0, a.Level < 99 ? 0 : 20, f + ".JobPointLevels"); // job points are main-job only
            Range(a.MeritLevels, a.Ability == JobAbility.DiabolicEye ? 1 : 0, 5, f + ".MeritLevels");
            if (a.Stacks < 0) throw new ArgumentException("Stacks must be ≥ 0.", f + ".Stacks");
            if (a.Ability is JobAbility.Innin or JobAbility.Yonin or JobAbility.Composure && a.Level < 99)
                throw new ArgumentException($"{a.Ability} works only on a main job (Level 99).", f + ".Level");
            switch (a.Ability)
            {
                case JobAbility.Innin or JobAbility.Yonin when a.Potency != 0: Range(a.Potency, 10, 30, f + ".Potency"); break;
                case JobAbility.SaberDance when a.Potency != 0: Range(a.Potency, 20, 50, f + ".Potency"); break;
                case JobAbility.BrazenRush: Range(a.Potency, 0, 100, f + ".Potency"); break;
                case JobAbility.Impetus: Range(a.Stacks, 0, 50, f + ".Stacks"); break;
            }
            if (!byId.TryAdd(a.Ability, a)) // erratum B5
                throw new ArgumentException($"{a.Ability} is selected twice; a selection holds each job ability at most once.", f + ".Ability");
        }
        if (byId.ContainsKey(JobAbility.Berserk) && byId.ContainsKey(JobAbility.Defender))
            throw new ArgumentException("Berserk and Defender overwrite each other.", nameof(BuffSelection.JobAbilities));
        if (byId.ContainsKey(JobAbility.Warcry) && byId.ContainsKey(JobAbility.BloodRage))
            throw new ArgumentException("Warcry and Blood Rage overwrite each other.", nameof(BuffSelection.JobAbilities));

        foreach (var a in byId.Values)
        {
            int L = a.Level, JP = a.JobPointLevels, M = a.MeritLevels, S = a.Stacks;
            switch (a.Ability)
            {
                case JobAbility.Berserk:
                {
                    decimal atk = (64 + 5 * LevelSteps(L)) / 256m;
                    acc.AddPercent(BuffStat.AttackPct, atk);
                    acc.AddPercent(BuffStat.RangedAttackPct, atk);
                    acc.AddPercent(BuffStat.DefensePct, -64 / 256m);
                    acc.AddFlat(BuffStat.AttackFlat, 2 * JP);
                    break;
                }
                case JobAbility.Warcry:
                {
                    decimal atk = ((L + 19) / 4) / 256m; // floor(L/4 + 4.75)
                    acc.AddPercent(BuffStat.AttackPct, atk);
                    acc.AddPercent(BuffStat.RangedAttackPct, atk);
                    acc.AddFlat(BuffStat.AttackFlat, 3 * JP);
                    break;
                }
                case JobAbility.Aggressor:
                    acc.AddFlat(BuffStat.AccuracyFlat, 25 + JP);
                    acc.AddFlat(BuffStat.EvasionFlat, -25);
                    break;
                case JobAbility.Defender:
                    acc.AddPercent(BuffStat.DefensePct, (64 + 5 * LevelSteps(L)) / 256m); // §8 A11
                    acc.AddPercent(BuffStat.AttackPct, -64 / 256m);
                    acc.AddPercent(BuffStat.RangedAttackPct, -64 / 256m);
                    acc.AddFlat(BuffStat.DefenseFlat, 3 * JP);
                    break;
                case JobAbility.BloodRage:
                    acc.AddFlat(BuffStat.CriticalHitRate, 20 + JP);
                    break;
                case JobAbility.BrazenRush:
                    acc.AddFlat(BuffStat.DoubleAttack, a.Potency == 0 ? 100 : a.Potency);
                    acc.AddFlat(BuffStat.AttackFlat, 4 * JP);
                    break;
                case JobAbility.MightyStrikes:
                    acc.AllMeleeHitsCritical = true;
                    acc.AddFlat(BuffStat.AccuracyFlat, 2 * JP);
                    break;
                case JobAbility.LastResort:
                {
                    decimal v = (64 + 5 * M) / 256m;
                    acc.AddPercent(BuffStat.AttackPct, v); // melee only
                    acc.AddPercent(BuffStat.DefensePct, -v);
                    acc.AddFlat(BuffStat.AttackFlat, 2 * JP);
                    if (L >= 45)
                    {
                        int d = byId.TryGetValue(JobAbility.DesperateBlows, out var db) ? db.MeritLevels : 0;
                        acc.JobAbilityHaste += PercentTo1024(15 + 2 * d);
                    }
                    break;
                }
                case JobAbility.DesperateBlows:
                    break; // carries MeritLevels for Last Resort only
                case JobAbility.Souleater:
                    acc.AddFlat(BuffStat.AccuracyFlat, 25);
                    break;
                case JobAbility.DiabolicEye:
                    acc.AddFlat(BuffStat.AccuracyFlat, 20 + 5 * (M - 1));
                    acc.AddFlat(BuffStat.HPPct, -15); // erratum B3: reported (Stat.HPPercent), not applied to HP
                    break;
                case JobAbility.Hasso:
                {
                    var h = new HassoContribution(L / 7 + JP, 10, PercentTo1024(10));
                    acc.AddFlat(BuffStat.STR, h.Str);
                    acc.AddFlat(BuffStat.AccuracyFlat, h.Accuracy);
                    acc.JobAbilityHaste += h.JobAbilityHaste1024;
                    acc.Hasso = h;
                    break;
                }
                case JobAbility.Focus:
                    acc.AddFlat(BuffStat.AccuracyFlat, L + 1 + JP);
                    acc.AddFlat(BuffStat.CriticalHitRate, (L + 1) * 0.2m); // exact (erratum B7)
                    break;
                case JobAbility.Dodge:
                    acc.AddFlat(BuffStat.EvasionFlat, L + 1 + 2 * JP);
                    break;
                case JobAbility.Counterstance:
                    acc.AddPercent(BuffStat.DefensePct, -0.5m);
                    acc.AddFlat(BuffStat.Counter, 45);
                    break;
                case JobAbility.Footwork:
                    acc.AddFlat(BuffStat.KickAttacks, 20);
                    break;
                case JobAbility.Impetus:
                    acc.AddFlat(BuffStat.AttackFlat, 2 * S); // job points not applied (§8 A12)
                    acc.AddFlat(BuffStat.CriticalHitRate, S);
                    break;
                case JobAbility.Innin:
                {
                    int p = a.Potency == 0 ? 30 : a.Potency;
                    acc.AddFlat(BuffStat.CriticalHitRate, p);
                    acc.AddFlat(BuffStat.EvasionFlat, -p);
                    acc.AddFlat(BuffStat.AccuracyFlat, JP);
                    break;
                }
                case JobAbility.Yonin:
                {
                    int p = a.Potency == 0 ? 30 : a.Potency;
                    acc.AddFlat(BuffStat.AccuracyFlat, -p);
                    acc.AddFlat(BuffStat.EvasionFlat, p + 2 * JP);
                    break;
                }
                case JobAbility.Composure:
                    acc.AddFlat(BuffStat.AccuracyFlat, (24 * L + 74) / 49 + JP);
                    break;
                case JobAbility.SaberDance:
                    acc.AddFlat(BuffStat.DoubleAttack, a.Potency == 0 ? 50 : a.Potency);
                    acc.SuppressDoubleAttackTrait = true;
                    break;
                case JobAbility.HasteSamba:
                    acc.JobAbilityHaste += 51 + 10 * M; // §8 A3
                    break;
                case JobAbility.Swordplay:
                {
                    int v = Math.Min(3 + 3 * S, 60 + JP);
                    acc.AddFlat(BuffStat.AccuracyFlat, v);
                    acc.AddFlat(BuffStat.EvasionFlat, v);
                    break;
                }
                case JobAbility.VelocityShot:
                    acc.RangedMultiplier = 1.15m;
                    acc.MeleeMultiplier = 0.85m;
                    acc.AddFlat(BuffStat.RangedAttackFlat, 2 * JP);
                    break;
                case JobAbility.Sharpshot:
                    acc.AddFlat(BuffStat.RangedAccuracyFlat, 40);
                    acc.AddFlat(BuffStat.RangedAttackFlat, 2 * JP);
                    break;
            }
        }
    }

    /// <summary>Explicit map (review M4): no reliance on enum ordering.</summary>
    internal static BuffStat ToBuffStat(BaseStat stat) => stat switch
    {
        BaseStat.STR => BuffStat.STR, BaseStat.DEX => BuffStat.DEX, BaseStat.VIT => BuffStat.VIT,
        BaseStat.AGI => BuffStat.AGI, BaseStat.INT => BuffStat.INT, BaseStat.MND => BuffStat.MND,
        BaseStat.CHR => BuffStat.CHR,
        _ => throw new ArgumentOutOfRangeException(nameof(stat)),
    };

    /// <summary>k = number of {50, 60, 70, 80, 90} ≤ L (Berserk, Defender).</summary>
    private static int LevelSteps(int level) => level < 50 ? 0 : Math.Min(5, (level - 40) / 10);

    /// <summary>§5: floor(percent × 1024 / 100).</summary>
    private static int PercentTo1024(int percent) => percent * 1024 / 100;

    // ---------------------------------------------------------------- validation helpers

    private static void Range(int value, int min, int max, string field)
    {
        if (value < min || value > max)
            throw new ArgumentException($"{field} = {value} is outside {min}..{max}.", field);
    }

    private static void Defined<T>(T value, string field) where T : struct, Enum
    {
        if (!Enum.IsDefined(value)) throw new ArgumentException($"{field}: unknown value {value}.", field);
    }

    // ---------------------------------------------------------------- accumulator

    private sealed class Accumulator
    {
        private readonly Dictionary<BuffStat, decimal> _flat = [];
        private readonly Dictionary<BuffStat, decimal> _pct = [];
        public readonly List<FoodPercent> Foods = [];
        public int MagicHaste, JobAbilityHaste, BlitzerDelay;
        public decimal MeleeMultiplier = 1m, RangedMultiplier = 1m;
        public bool AllMeleeHitsCritical, SuppressDoubleAttackTrait;
        public HassoContribution? Hasso;

        public void AddFlat(BuffStat stat, decimal value) => _flat[stat] = _flat.GetValueOrDefault(stat) + value;

        public void AddPercent(BuffStat stat, decimal value) => _pct[stat] = _pct.GetValueOrDefault(stat) + value;

        public void AddFlatOrHaste(TargetStat t, int value) => AddFlatOrHaste(t, (decimal)value);

        /// <summary>Haste and Blitzer's delay are whole /1024 and percent units; a flat stat may carry decimals (B7, B9).</summary>
        public void AddFlatOrHaste(TargetStat t, decimal value)
        {
            switch (t.Target)
            {
                case BuffTarget.MagicHaste: MagicHaste += (int)value; break;
                case BuffTarget.MeleeDelayReduction: BlitzerDelay += (int)value; break;
                default: AddFlat(t.Stat, value); break;
            }
        }

        public BuffEffects Build() => new()
        {
            Flat = _flat.ToFrozenDictionary(),   // review M5: immutable results
            Percent = _pct.ToFrozenDictionary(),
            FoodPercents = Foods.ToArray(),
            MeleeAttackMultiplier = MeleeMultiplier,
            RangedAttackMultiplier = RangedMultiplier,
            MagicHaste1024 = MagicHaste,           // raw: StatCalculator caps (§4 item 10 erratum)
            JobAbilityHaste1024 = JobAbilityHaste, // raw
            MeleeDelayReductionPct = Math.Min(15, BlitzerDelay),
            AllMeleeHitsCritical = AllMeleeHitsCritical,
            SuppressDoubleAttackTrait = SuppressDoubleAttackTrait,
            HassoRequiresTwoHanded = Hasso is not null,
            Hasso = Hasso ?? default,
        };
    }
}
