using System.Diagnostics;

namespace FFXIGearOptimizer.Engine.Enemies;

/// <summary>Enemy stats after debuffs (spec 03). All arithmetic is decimal; integers only at each stat's final step.</summary>
public static class EnemyCalculator
{
    private const decimal Denominator1024 = 1024m;

    /// <summary>Magic Defense Bonus floor: "Enemy magic defense cannot be lowered below 50" read as 100 + MDB ≥ 50 (spec 03, 5.4, [A16]).</summary>
    private const int MinimumMagicDefense = -50;

    /// <summary>Upper bound for every caller-supplied point potency (errata N2).</summary>
    private const int MaximumPointPotency = 9999;

    /// <summary>Validates (2.1, 7.3), resolves geomancy potency (3.5), then applies section 5.</summary>
    public static EnemyStats Apply(Enemy enemy, DebuffSelection debuffs)
    {
        ArgumentNullException.ThrowIfNull(enemy);
        ArgumentNullException.ThrowIfNull(debuffs);
        ValidateEnemy(enemy);
        ValidateSelection(debuffs);

        // 5.1 Defense
        decimal defenseDown = DiaFraction(debuffs) + SluggishDazePercent(debuffs.SluggishDazeLevel) / 100m
            + DefenseDownPercent(debuffs) / 100m
            + (debuffs.Frailty is null ? 0m : GeomancyPotency(GeoSpell.Frailty, debuffs.Frailty) / 100m);
        int defense;
        if (enemy.Defense == 0)
        {
            defense = 0; // [A2]
        }
        else
        {
            decimal raw = enemy.Defense * (1m - defenseDown);
            defense = (int)Math.Max(1m, Math.Floor(raw)); // [A1], minimum 1 from S1
        }

        // Point sums are accumulated in long (errata N2): every term is validated to 0..9999 or a small
        // fixed value, so the sums cannot overflow, and a non-negative reduction never raises a stat.

        // 5.2 Evasion
        long evasionDown = (long)EvasionDownPoints(debuffs)
            + (debuffs.Torpor is null ? 0L : (long)GeomancyPotency(GeoSpell.Torpor, debuffs.Torpor))
            + 4L * (debuffs.LethargicDazeLevel == 0 ? 0 : debuffs.LethargicDazeLevel + 1);
        int evasion = ReduceTo(enemy.Evasion, evasionDown, 0);

        // 5.3 Magic evasion
        long magicEvasionDown = (long)FrazzlePoints(debuffs)
            + (debuffs.Languor is null ? 0L : (long)GeomancyPotency(GeoSpell.Languor, debuffs.Languor))
            + 3L * debuffs.WeakenedDazeLevel;
        int magicEvasion = ReduceTo(enemy.MagicEvasion, magicEvasionDown, 0);

        // 5.4 Magic defense
        long magicDefenseDown = (long)MagicDefenseDownPoints(debuffs)
            + (debuffs.Malaise is null ? 0L : (long)GeomancyPotency(GeoSpell.Malaise, debuffs.Malaise));
        int magicDefense = ReduceTo(enemy.MagicDefense, magicDefenseDown, MinimumMagicDefense);

        return new EnemyStats(enemy, defense, evasion, magicEvasion, magicDefense,
            defenseDown, checked((int)evasionDown), checked((int)magicEvasionDown), checked((int)magicDefenseDown));
    }

    /// <summary>
    /// <c>max(floor, base − reduction)</c> in 64-bit arithmetic, never above <paramref name="baseValue"/>.
    /// A base already at or below the floor is returned unchanged (only reductions are floored).
    /// </summary>
    private static int ReduceTo(int baseValue, long reduction, int floor)
    {
        long reduced = Math.Max(floor, (long)baseValue - reduction);
        return (int)Math.Min(baseValue, reduced);
    }

    // ---- Defense parts ----

    private static decimal DiaFraction(DebuffSelection d)
    {
        int numerator = d.Dia switch
        {
            DiaTier.None => 0,
            DiaTier.Dia => 104,
            DiaTier.DiaII => 156,
            DiaTier.DiaIII => 208,
            _ => throw NotValidated(),
        };
        if (numerator > 0 && d.LightShot)
        {
            numerator += 28; // 3.1.2, once; nothing without Dia [A3]
        }
        return numerator / Denominator1024;
    }

    /// <summary>Sluggish Daze: 5% at level 1, +2% per level after (S5, S35).</summary>
    private static decimal SluggishDazePercent(int level) => level == 0 ? 0m : 5m + 2m * (level - 1);

    private static decimal DefenseDownPercent(DebuffSelection d) => d.DefenseDown switch
    {
        DefenseDownEffect.None => 0m,
        DefenseDownEffect.ArmorBreak => 25m,
        DefenseDownEffect.FullBreak => 12.5m,
        DefenseDownEffect.ShellCrusher => 25m,
        DefenseDownEffect.TachiAgeha => 25m,
        DefenseDownEffect.MetatronTorment => 18.75m,
        DefenseDownEffect.GarlandOfBliss => 12.5m,
        DefenseDownEffect.Angon => 20m + d.AngonMeritBonus,
        DefenseDownEffect.SpiritSurgeJump => 20m,
        DefenseDownEffect.AcidBolt => 12.5m,
        DefenseDownEffect.GashingBolt => 12.5m,
        DefenseDownEffect.AbrasionBolt => 20.5m,
        DefenseDownEffect.Tourbillion => 33m,
        DefenseDownEffect.Bilgestorm => 25m,
        DefenseDownEffect.TenebralCrush => 20m,
        DefenseDownEffect.SweepingGouge => 15m,
        DefenseDownEffect.BenthicTyphoon => 10m,
        DefenseDownEffect.Enervation => 10m,
        DefenseDownEffect.FrightfulRoar => 10m,
        DefenseDownEffect.Seedspray => 8m,
        DefenseDownEffect.CorrosiveOoze => 5m,
        DefenseDownEffect.Gungnir => 17.5m,
        DefenseDownEffect.NitricBaselard => 18.75m,
        DefenseDownEffect.OxidantBaselard => 12.5m,
        DefenseDownEffect.SwoopingFrenzy => 25m,
        DefenseDownEffect.Rhinowrecker => 25m,
        DefenseDownEffect.SweepingGougeRaaz => 25m,
        DefenseDownEffect.TortoiseStomp => 25m,
        DefenseDownEffect.CorrosiveOozeSlug => 33m,
        DefenseDownEffect.ArmorShatterer => 15m,
        DefenseDownEffect.Custom => d.DefenseDownCustomPercent!.Value,
        _ => throw NotValidated(),
    };

    // ---- Evasion / magic evasion / magic defense parts ----

    private static int? DefaultEvasionDown(EvasionDownEffect e) => e switch
    {
        EvasionDownEffect.None => 0,
        EvasionDownEffect.Distract => 35,
        EvasionDownEffect.DistractII => 50,
        EvasionDownEffect.DistractIII => 130,
        EvasionDownEffect.Feint => 150,
        EvasionDownEffect.ShieldBreak => 40,
        EvasionDownEffect.FullBreak => 20,
        EvasionDownEffect.Randgrith => 32,
        EvasionDownEffect.PyrrhicKleos => 10,
        EvasionDownEffect.Infrasonics => 20,
        EvasionDownEffect.InfrasonicsLizard => 40,
        EvasionDownEffect.HiFreqFieldBeetle => 40,
        EvasionDownEffect.Knockout => 50,
        EvasionDownEffect.DiamondStorm => 25,
        EvasionDownEffect.Custom => null,
        _ => throw NotValidated(),
    };

    private static bool EvasionDownAcceptsOverride(EvasionDownEffect e) => e is EvasionDownEffect.Distract
        or EvasionDownEffect.DistractII or EvasionDownEffect.DistractIII or EvasionDownEffect.Feint;

    private static int EvasionDownPoints(DebuffSelection d) =>
        d.EvasionDownPotency ?? DefaultEvasionDown(d.EvasionDown)!.Value;

    private static int FrazzlePoints(DebuffSelection d)
    {
        int listed = d.Frazzle switch
        {
            FrazzleTier.None => 0,
            FrazzleTier.Frazzle => 35,
            FrazzleTier.FrazzleII => 50,
            FrazzleTier.FrazzleIII => 130,
            _ => throw NotValidated(),
        };
        return d.FrazzlePotency ?? listed;
    }

    private static int MagicDefenseDownPoints(DebuffSelection d) => d.MagicDefenseDown switch
    {
        MagicDefenseDownEffect.None => 0,
        MagicDefenseDownEffect.TearingGust => 30,
        MagicDefenseDownEffect.BenthicTyphoon => 10,
        MagicDefenseDownEffect.AcridStream => 10,
        MagicDefenseDownEffect.Enervation => 8,
        MagicDefenseDownEffect.Shattersoul => 10,
        MagicDefenseDownEffect.Vidohunir => 10,
        MagicDefenseDownEffect.SwoopingFrenzy => 25,
        MagicDefenseDownEffect.PestilentPlume => 25,
        MagicDefenseDownEffect.Custom => d.MagicDefenseDownCustom!.Value,
        _ => throw NotValidated(),
    };

    // ---- Geomancy (3.1.4, 3.2.2, 3.3.2, 3.4.2, 3.5) ----

    private enum GeoSpell { Frailty, Torpor, Languor, Malaise }

    /// <summary>0-skill value, 900-skill value, and Geomancy+ values (Eminent Bell, Dunna/Nepote/Bagua, Bagua +1, Bagua +2, Idris) per S18.</summary>
    private sealed record GeoRow(decimal Min, decimal Max, decimal EminentBell, decimal Dunna, decimal BaguaPlus1, decimal BaguaPlus2, decimal Idris);

    private static readonly GeoRow FrailtyRow = new(2.7m, 14.8m, 8.1m, 13.5m, 16.2m, 18.9m, 27m);
    private static readonly GeoRow TorporLanguorRow = new(1m, 50m, 15m, 25m, 30m, 35m, 50m);
    private static readonly GeoRow MalaiseRow = new(3m, 15m, 9m, 15m, 18m, 21m, 30m);

    private static GeoRow GeoTable(GeoSpell spell) => spell switch
    {
        GeoSpell.Frailty => FrailtyRow,
        GeoSpell.Torpor or GeoSpell.Languor => TorporLanguorRow,
        GeoSpell.Malaise => MalaiseRow,
        _ => throw new UnreachableException(),
    };

    /// <summary>For switch arms that <see cref="ValidateSelection"/> has already ruled out.</summary>
    private static UnreachableException NotValidated() => new("Value should have been rejected by validation.");

    private static decimal ItemValue(GeoSpell spell, GeomancyPlusItem item)
    {
        var row = GeoTable(spell);
        return item switch
        {
            GeomancyPlusItem.None => 0m,
            GeomancyPlusItem.EminentBell => row.EminentBell,
            GeomancyPlusItem.Dunna or GeomancyPlusItem.NepoteBell or GeomancyPlusItem.BaguaCharm => row.Dunna,
            GeomancyPlusItem.BaguaCharmPlus1 => row.BaguaPlus1,
            GeomancyPlusItem.BaguaCharmPlus2 => row.BaguaPlus2,
            GeomancyPlusItem.Idris => row.Idris,
            _ => throw NotValidated(),
        };
    }

    /// <summary>Potency in the spell's unit: percent for Frailty, points otherwise.</summary>
    private static decimal GeomancyPotency(GeoSpell spell, GeomancyDebuff g)
    {
        decimal basePotency = g.BasePotency ?? GeoTable(spell).Max; // [A11]
        decimal withItem = basePotency + ItemValue(spell, g.Item);
        return g.Enhancement switch
        {
            GeomancyEnhancement.None => withItem,
            GeomancyEnhancement.Bolster => 2m * withItem,
            // Floored in the spell's unit: 0.1% for Frailty, whole points otherwise [A12].
            GeomancyEnhancement.BlazeOfGlory => spell == GeoSpell.Frailty
                ? Math.Floor(1.5m * withItem * 10m) / 10m
                : Math.Floor(1.5m * withItem),
            GeomancyEnhancement.Entrust => basePotency, // S29: caster's Geomancy+ ignored
            _ => throw NotValidated(),
        };
    }

    // ---- Validation ----

    private static string Param(string member) => $"{nameof(DebuffSelection)}.{member}";

    private static void ValidateEnemy(Enemy e)
    {
        if (e.Level < 1)
            throw new ArgumentOutOfRangeException($"{nameof(Enemy)}.{nameof(e.Level)}", e.Level, "Level must be at least 1.");
        if (e.Defense < 0)
            throw new ArgumentOutOfRangeException($"{nameof(Enemy)}.{nameof(e.Defense)}", e.Defense, "Defense cannot be negative.");
        if (e.Evasion < 0)
            throw new ArgumentOutOfRangeException($"{nameof(Enemy)}.{nameof(e.Evasion)}", e.Evasion, "Evasion cannot be negative.");
        if (e.MagicEvasion < 0)
            throw new ArgumentOutOfRangeException($"{nameof(Enemy)}.{nameof(e.MagicEvasion)}", e.MagicEvasion, "Magic evasion cannot be negative.");
        if (e.MagicDefense < MinimumMagicDefense)
            throw new ArgumentOutOfRangeException($"{nameof(Enemy)}.{nameof(e.MagicDefense)}", e.MagicDefense, "Magic defense (MDB) cannot be below -50.");
    }

    private static void ValidateSelection(DebuffSelection d)
    {
        RequireEnum(d.Dia, nameof(d.Dia));
        RequireEnum(d.DefenseDown, nameof(d.DefenseDown));
        RequireEnum(d.EvasionDown, nameof(d.EvasionDown));
        RequireEnum(d.Frazzle, nameof(d.Frazzle));
        RequireEnum(d.MagicDefenseDown, nameof(d.MagicDefenseDown));

        RequireLevel(d.SluggishDazeLevel, nameof(d.SluggishDazeLevel));
        RequireLevel(d.LethargicDazeLevel, nameof(d.LethargicDazeLevel));
        RequireLevel(d.WeakenedDazeLevel, nameof(d.WeakenedDazeLevel));

        // Defense Down custom percent: required (0–100) iff Custom.
        if (d.DefenseDown == DefenseDownEffect.Custom)
        {
            if (d.DefenseDownCustomPercent is not { } pct)
                throw new ArgumentException("Required when DefenseDown is Custom.", Param(nameof(d.DefenseDownCustomPercent)));
            if (pct < 0m || pct > 100m)
                throw new ArgumentOutOfRangeException(Param(nameof(d.DefenseDownCustomPercent)), pct, "Must be 0–100.");
        }
        else if (d.DefenseDownCustomPercent is not null)
        {
            throw new ArgumentException("Must be null unless DefenseDown is Custom.", Param(nameof(d.DefenseDownCustomPercent)));
        }

        // Angon merit bonus: 0–5, non-zero only with Angon.
        if (d.AngonMeritBonus < 0 || d.AngonMeritBonus > 5)
            throw new ArgumentOutOfRangeException(Param(nameof(d.AngonMeritBonus)), d.AngonMeritBonus, "Must be 0–5.");
        if (d.AngonMeritBonus != 0 && d.DefenseDown != DefenseDownEffect.Angon)
            throw new ArgumentException("Must be 0 unless DefenseDown is Angon.", Param(nameof(d.AngonMeritBonus)));

        // Evasion Down potency.
        if (!(EvasionDownAcceptsOverride(d.EvasionDown) || d.EvasionDown == EvasionDownEffect.Custom))
        {
            if (d.EvasionDownPotency is not null)
                throw new ArgumentException($"Must be null for {d.EvasionDown}.", Param(nameof(d.EvasionDownPotency)));
        }
        else if (d.EvasionDown == EvasionDownEffect.Custom && d.EvasionDownPotency is null)
        {
            throw new ArgumentException("Required when EvasionDown is Custom.", Param(nameof(d.EvasionDownPotency)));
        }
        RequirePointPotency(d.EvasionDownPotency, nameof(d.EvasionDownPotency));

        // Frazzle potency.
        if (d.Frazzle == FrazzleTier.None && d.FrazzlePotency is not null)
            throw new ArgumentException("Must be null when Frazzle is None.", Param(nameof(d.FrazzlePotency)));
        RequirePointPotency(d.FrazzlePotency, nameof(d.FrazzlePotency));

        // Magic Defense Down custom.
        if (d.MagicDefenseDown == MagicDefenseDownEffect.Custom)
        {
            if (d.MagicDefenseDownCustom is null)
                throw new ArgumentException("Required when MagicDefenseDown is Custom.", Param(nameof(d.MagicDefenseDownCustom)));
            RequirePointPotency(d.MagicDefenseDownCustom, nameof(d.MagicDefenseDownCustom));
        }
        else if (d.MagicDefenseDownCustom is not null)
        {
            throw new ArgumentException("Must be null unless MagicDefenseDown is Custom.", Param(nameof(d.MagicDefenseDownCustom)));
        }

        ValidateGeomancy(GeoSpell.Frailty, d.Frailty);
        ValidateGeomancy(GeoSpell.Torpor, d.Torpor);
        ValidateGeomancy(GeoSpell.Languor, d.Languor);
        ValidateGeomancy(GeoSpell.Malaise, d.Malaise);
    }

    private static void ValidateGeomancy(GeoSpell spell, GeomancyDebuff? g)
    {
        if (g is null) return;
        string name = Param(spell.ToString());
        if (!Enum.IsDefined(g.Source))
            throw new ArgumentOutOfRangeException(name, g.Source, "Unknown geomancy source.");
        if (!Enum.IsDefined(g.Item))
            throw new ArgumentOutOfRangeException(name, g.Item, "Unknown Geomancy+ item.");
        if (!Enum.IsDefined(g.Enhancement))
            throw new ArgumentOutOfRangeException(name, g.Enhancement, "Unknown enhancement.");

        if (g.BasePotency is { } b)
        {
            // Point spells: errata N2 bound (0–9999) first; the spell's own skill range below is narrower.
            if (spell != GeoSpell.Frailty && (b < 0m || b > MaximumPointPotency))
                throw new ArgumentOutOfRangeException(name, b, $"Must be 0–{MaximumPointPotency}.");
            if (spell != GeoSpell.Frailty && b != decimal.Truncate(b))
                throw new ArgumentException($"{spell} base potency must be whole points.", name);
            var row = GeoTable(spell);
            if (b < row.Min || b > row.Max)
                throw new ArgumentOutOfRangeException(name, b, $"{spell} base potency must be {row.Min}–{row.Max}.");
        }

        // [A13] Blaze of Glory is luopan-only.
        if (g.Enhancement == GeomancyEnhancement.BlazeOfGlory && g.Source != GeomancySource.Geocolure)
            throw new ArgumentException("Blaze of Glory applies only to a Geocolure (luopan).", name);
        // Errata N1: Entrust is valid only with an Indicolure source (Entrust rev 677949).
        if (g.Enhancement == GeomancyEnhancement.Entrust && g.Source != GeomancySource.Indicolure)
            throw new ArgumentException("Entrust applies only to an Indicolure.", name);
    }

    private static void RequireEnum<T>(T value, string member) where T : struct, Enum
    {
        if (!Enum.IsDefined(value))
            throw new ArgumentOutOfRangeException(Param(member), value, "Unknown value.");
    }

    private static void RequirePointPotency(int? value, string member)
    {
        if (value is < 0 or > MaximumPointPotency)
            throw new ArgumentOutOfRangeException(Param(member), value, $"Must be 0–{MaximumPointPotency}.");
    }

    private static void RequireLevel(int level, string member)
    {
        if (level < 0 || level > 10)
            throw new ArgumentOutOfRangeException(Param(member), level, "Must be 0–10.");
    }
}
