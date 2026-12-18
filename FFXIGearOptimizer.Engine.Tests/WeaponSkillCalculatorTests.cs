using AwesomeAssertions;
using FFXIGearOptimizer.Engine.Buffs;
using FFXIGearOptimizer.Engine.Enemies;
using FFXIGearOptimizer.Engine.WeaponSkills;
using Calc = FFXIGearOptimizer.Engine.WeaponSkills.WeaponSkillCalculator;

namespace FFXIGearOptimizer.Engine.Tests;

/// <summary>Spec 04 (physical and ranged weapon skills): every §6 worked example, the §7 tests and the edge cases.</summary>
public class WeaponSkillCalculatorTests
{
    // ================================================================ helpers

    private static readonly Lazy<WeaponSkillCatalog> LazyCatalog =
        new(() => WeaponSkillCatalog.Load(Path.Combine(TestData.RebuiltDataDirectory, "weaponskills.json")));

    private static WeaponSkillCatalog Catalog => LazyCatalog.Value;

    private static WeaponSkill Ws(string name)
    {
        var ws = Catalog.Find(name);
        ws.Should().NotBeNull($"'{name}' should be in weaponskills.json");
        return ws!;
    }

    private static EnemyStats Enemy(string name, int level, int defense, int evasion, int vit, int agi) =>
        EnemyCalculator.Apply(new Enemy(name, level, defense, evasion, vit, agi, 200, 200, 200, 600, 0, 0), DebuffSelection.None);

    private static EnemyStats TargetA => EnemyCalculator.Apply(
        new Enemy("Target A", 135, 1000, 1000, 280, 260, 200, 200, 200, 600, 0, 0), DebuffSelection.None);

    private static EnemyStats TargetB => EnemyCalculator.Apply(
        new Enemy("Target B", 100, 300, 500, 120, 120, 100, 100, 100, 300, 0, 0), DebuffSelection.None);

    private static EnemyStats TargetBPrime => EnemyCalculator.Apply(
        new Enemy("Target B", 100, 400, 500, 120, 120, 100, 100, 100, 300, 0, 0), DebuffSelection.None);

    /// <summary>§5: every non-integer within 1e-6 relative.</summary>
    private static void Rel(decimal actual, decimal expected, string because = "")
    {
        decimal tol = expected == 0 ? 1e-9m : Math.Abs(expected) * 1e-6m;
        Math.Abs(actual - expected).Should().BeLessThanOrEqualTo(tol, $"{because}: expected {expected}, got {actual}");
    }

    private static WsHitGroup G(WsResult r, WsHitGroupKind kind)
    {
        var g = r.HitGroups.SingleOrDefault(x => x.Kind == kind);
        g.Should().NotBeNull($"group {kind} should be present");
        return g!;
    }

    private static void Group(WsResult r, WsHitGroupKind kind, decimal count, int baseDamage, int hitRate, int critRate,
        decimal pdifNonCrit, decimal perSwing)
    {
        var g = G(r, kind);
        Rel(g.ExpectedCount, count, $"{kind} count");
        g.BaseDamage.Should().Be(baseDamage, $"{kind} base");
        g.HitRate.Should().Be(hitRate, $"{kind} hit rate");
        g.CritRate.Should().Be(critRate, $"{kind} crit rate");
        Rel(g.PdifNonCrit, pdifNonCrit, $"{kind} Qn");
        Rel(g.DamagePerSwing, perSwing, $"{kind} per swing");
    }

    private static WsResult Ok(WsResult r)
    {
        r.Status.Should().Be(WsStatus.Ok, r.Message);
        return r;
    }

    // ---- §6 attackers, given directly

    /// <summary>Example 1: Naegling, shield in Sub, Fotia Gorget.</summary>
    private static WsAttacker Ex1Attacker => new()
    {
        MainWeapon = new WsWeapon("Sword", 166, 240),
        Str = 330, Dex = 250, Mnd = 250, Accuracy = 1250, Attack = 1500, CritRate = 20, CritDamage = 18,
        WeaponSkillDamage = 45, WeaponSkillAccuracy = 10, Pdl = 10, DamageLimitTrait = 51, TpBonusMelee = 1230,
        DoubleAttack = 40, StoreTp = 20, TpDelayMain = 240, FtpBonus = 0.09765625m,
    };

    private static WsOptions Ex1Options => new() { WeaponSkillPotencyPercent = 15 };

    /// <summary>Example 2: spec 01 §6 (d) mapped by §2.2.</summary>
    private static WsAttacker Ex2Attacker => new()
    {
        MainWeapon = new WsWeapon("Great Axe", 352, 480),
        Str = 279, Dex = 235, Vit = 279, Accuracy = 1039, Attack = 1581, CritRate = 20, CritDamage = 18,
        WeaponSkillDamage = 12, Pdl = 13, DamageLimitTrait = 51, TpBonusMelee = 750,
        DoubleAttack = 46, TripleAttack = 2, QuadAttack = 3, StoreTp = 30, TpDelayMain = 480,
        WscBonus = new Dictionary<string, decimal> { ["DEX"] = 0.10m },
    };

    /// <summary>Example 3: spec 01 §6 (e).</summary>
    private static WsAttacker Ex3Attacker => new()
    {
        MainWeapon = new WsWeapon("Katana", 166, 227), OffWeapon = new WsWeapon("Katana", 163, 227),
        Str = 318, Dex = 347, Accuracy = 1378, AccuracyOffHand = 1359, Attack = 1251, AttackOffHand = 1071,
        CritRate = 18, CritRateOffHand = 18, WeaponSkillDamage = 10, Pdl = 14, DamageLimitTrait = 26, TpBonusMelee = 500,
        DoubleAttack = 12, StoreTp = 57, TpDelayMain = 68.1m,
    };

    /// <summary>Example 4: Twashtar R15 + Gleti's Knife R30.</summary>
    private static WsAttacker Ex4Attacker => new()
    {
        MainWeapon = new WsWeapon("Dagger", 128, 176), OffWeapon = new WsWeapon("Dagger", 144, 200),
        Str = 280, Dex = 400, Agi = 300, Accuracy = 1300, AccuracyOffHand = 1280, Attack = 1350, AttackOffHand = 1200,
        CritRate = 15, CritRateOffHand = 20, CritDamage = 30, WeaponSkillDamage = 40, Pdl = 0, DamageLimitTrait = 26,
        TpBonusMelee = 250, TripleAttack = 25, StoreTp = 10, TpDelayMain = 105.28m,
    };

    /// <summary>Example 5: Fomalhaut R15 + Chrono Bullet, Fotia Gorget + Belt.</summary>
    private static WsAttacker Ex5Attacker => new()
    {
        RangedWeapon = new WsWeapon("Marksmanship", 176, 600) { ItemType = "Gun" },
        Ammo = new WsWeapon("Marksmanship", 300, 240) { ItemType = "Bullet" },
        Str = 250, Agi = 350, RangedAccuracy = 1300, RangedAttack = 1400, RangedCritRate = 10, WeaponSkillDamage = 30,
        WeaponSkillAccuracy = 20, Pdl = 0, DamageLimitTrait = 77, TpBonusRanged = 750, TrueShot = 23, StoreTp = 20,
        FtpBonus = 0.1953125m,
    };

    /// <summary>Example 6: Gandiva R15 + Chrono Arrow.</summary>
    private static WsAttacker Ex6Attacker => new()
    {
        RangedWeapon = new WsWeapon("Archery", 293, 490) { ItemType = "Bow" }, Ammo = new WsWeapon("Archery", 110, 90) { ItemType = "Arrow" },
        Str = 240, Dex = 330, Agi = 360, RangedAccuracy = 1350, RangedAttack = 1450, RangedCritRate = 10, CritDamage = 10,
        WeaponSkillDamage = 20, Pdl = 0, DamageLimitTrait = 77, TpBonusRanged = 500, TrueShot = 23, StoreTp = 20,
    };

    /// <summary>Example 7: Tauret + Gleti's Knife R30.</summary>
    private static WsAttacker Ex7Attacker => new()
    {
        MainWeapon = new WsWeapon("Dagger", 125, 180), OffWeapon = new WsWeapon("Dagger", 144, 200),
        Str = 260, Dex = 380, Accuracy = 1300, AccuracyOffHand = 1290, Attack = 1300, AttackOffHand = 1150,
        CritRate = 15, CritRateOffHand = 20, CritDamage = 30, WeaponSkillDamage = 20, Pdl = 5, DamageLimitTrait = 26,
        TpBonusMelee = 250, DoubleAttack = 10, TripleAttack = 30, QuadAttack = 5, StoreTp = 20, TpDelayMain = 123.5m,
    };

    // ================================================================ §6 worked examples

    [Fact]
    public void Example1_SavageBlade_SingleWield_FotiaGorget_DoubleAttack_Potency()
    {
        var r = Ok(Calc.Physical(Ex1Attacker, TargetA, Ws("Savage Blade"), 1000, Ex1Options));

        r.EffectiveTp.Should().Be(2230);
        Calc.Interpolate(4.0m, 10.25m, 13.75m, 2230).Should().Be(11.055m);
        r.FtpFirstHit.Should().Be(11.15265625m);
        r.FtpOtherHits.Should().Be(1m);
        r.Wsc.Should().Be(290);
        Calc.WeaponRank(166, false).Should().Be(18);
        Calc.FStr(330 - 280, 18).Should().Be(13.5m);
        Calc.PdifCap(Calc.CapClass.OneHanded, false, 51, 10).Should().Be(3.794140625m);
        Calc.PdifCap(Calc.CapClass.OneHanded, true, 51, 10).Should().Be(4.894140625m);
        G(r, WsHitGroupKind.MainFirst).Ratio.Should().Be(1.5m);
        Rel(G(r, WsHitGroupKind.MainFirst).DamagePerLandedHit, 12864.627016m, "MainFirst landed");
        Rel(G(r, WsHitGroupKind.MainOther).DamagePerLandedHit, 794.698516m, "MainOther landed");

        Group(r, WsHitGroupKind.MainFirst, 1, 5236, 99, 0, 1.4375m, 12735.980745m);
        Group(r, WsHitGroupKind.MainOther, 1.4m, 469, 99, 0, 1.4375m, 786.751530m);
        r.HitGroups.Should().HaveCount(2);
        Rel(r.ExpectedSwings, 2.4m, "swings");
        Rel(r.ExpectedDamage, 13837.432888m, "ExpectedDamage");

        Calc.FirstHitTp(240, 20).Should().Be(90);
        Calc.OtherHitTp(20).Should().Be(12);
        Rel(r.ExpectedTpReturn, 105.732m, "ExpectedTpReturn");
        r.ExpectedConserveTp.Should().Be(0);
    }

    [Fact]
    public void Example2_Upheaval_TwoHanded_QuadTripleDouble()
    {
        var r = Ok(Calc.Physical(Ex2Attacker, TargetA, Ws("Upheaval"), 1500));

        r.EffectiveTp.Should().Be(2250);
        r.FtpFirstHit.Should().Be(4.25m);
        r.FtpOtherHits.Should().Be(1m);
        r.Wsc.Should().Be(260);
        Calc.WeaponRank(352, false).Should().Be(39);
        Calc.FStr(279 - 280, 39).Should().Be(1.75m);
        G(r, WsHitGroupKind.MainFirst).Ratio.Should().Be(1.581m);
        Rel(Calc.PdifCap(Calc.CapClass.TwoHanded, false, 51, 13), 4.462617188m, "cap");
        Rel(Calc.PdifCap(Calc.CapClass.TwoHanded, true, 51, 13), 5.592617188m, "crit cap");

        Group(r, WsHitGroupKind.MainFirst, 1, 2608, 95, 0, 1.5171875m, 4315.313345m);
        Group(r, WsHitGroupKind.MainOther, 3.566076m, 613, 94, 0, 1.5171875m, 896.089626m);
        Rel(r.ExpectedDamage, 7510.837053m, "ExpectedDamage");

        Calc.FirstHitTp(480, 30).Should().Be(174);
        Calc.OtherHitTp(30).Should().Be(13);
        Rel(r.ExpectedTpReturn, 208.877449m, "ExpectedTpReturn");
    }

    [Fact]
    public void Example2b_Upheaval_WithLevelCorrection()
    {
        var r = Ok(Calc.Physical(Ex2Attacker, TargetA, Ws("Upheaval"), 1500, new WsOptions { AttackerLevel = 119 }));

        G(r, WsHitGroupKind.MainFirst).Ratio.Should().Be(0.831m);
        Rel(Calc.ClampedMean(0.831m * 1176m / 1024m - 448m / 1024m, 1.131m, 100m), 0.823925781m, "M");
        Group(r, WsHitGroupKind.MainFirst, 1, 2608, 95, 0, 0.882558496m, 2510.247716m);
        Group(r, WsHitGroupKind.MainOther, 3.566076m, 613, 64, 0, 0.882558496m, 354.901483m);
        Rel(r.ExpectedDamage, 3775.853376m, "ExpectedDamage");
        Rel(r.ExpectedTpReturn, 194.969752m, "ExpectedTpReturn");
    }

    [Fact]
    public void Example3_BladeShun_DualWield_AttackVariesWithTp_Replicating()
    {
        var r = Ok(Calc.Physical(Ex3Attacker, TargetA, Ws("Blade: Shun"), 2000));

        r.EffectiveTp.Should().Be(2500);
        r.FtpFirstHit.Should().Be(1m);
        r.FtpOtherHits.Should().Be(1m);
        Calc.Interpolate(1.0m, 2.0m, 3.0m, 2500).Should().Be(2.5m);
        r.Wsc.Should().Be(294);
        Calc.FStr(318 - 280, 18).Should().Be(10.5m);
        Calc.PdifCap(Calc.CapClass.OneHanded, false, 26, 14).Should().Be(3.82078125m);
        G(r, WsHitGroupKind.MainFirst).Ratio.Should().Be(3.127m);
        G(r, WsHitGroupKind.OffHandFirst).Ratio.Should().Be(2.677m);

        Group(r, WsHitGroupKind.MainFirst, 1, 470, 99, 0, 3.127m, 1640.504720m);
        Group(r, WsHitGroupKind.MainOther, 4.12m, 470, 99, 0, 3.127m, 1491.367927m);
        Group(r, WsHitGroupKind.OffHandFirst, 1, 467, 95, 0, 2.677m, 1217.342326m);
        Group(r, WsHitGroupKind.OffHandOther, 0.12m, 467, 95, 0, 2.677m, 1217.342326m);
        Rel(r.ExpectedDamage, 9148.363987m, "ExpectedDamage");

        Calc.FirstHitTp(68.1m, 57).Should().Be(64);
        Calc.OtherHitTp(57).Should().Be(15);
        Rel(r.ExpectedTpReturn, 187.052m, "ExpectedTpReturn");
    }

    [Fact]
    public void Example4_RudrasStorm_SneakAttack_ThiefDualWield()
    {
        var r = Ok(Calc.Physical(Ex4Attacker, TargetA, Ws("Rudra's Storm"), 1500,
            new WsOptions { SneakAttack = true, ThiefMainJob = true }));

        r.EffectiveTp.Should().Be(1750);
        r.FtpFirstHit.Should().Be(8.8925m);
        r.FtpOtherHits.Should().Be(1m);
        r.Wsc.Should().Be(320);
        Calc.FStr(0, 14).Should().Be(2m);
        Calc.FStr(0, 16).Should().Be(2m);
        Calc.PdifCap(Calc.CapClass.OneHanded, false, 26, 0).Should().Be(3.3515625m);
        Calc.PdifCap(Calc.CapClass.OneHanded, true, 26, 0).Should().Be(4.3515625m);
        Rel(G(r, WsHitGroupKind.MainFirst).PdifCrit, 2.343261719m, "Qc main");

        Group(r, WsHitGroupKind.MainFirst, 1, 4401, 100, 100, 1.281875m, 19238.332195m);
        Group(r, WsHitGroupKind.MainOther, 0.5m, 450, 99, 0, 1.281875m, 585.352195m);
        Group(r, WsHitGroupKind.OffHandFirst, 1, 466, 100, 0, 1.146948438m, 547.839921m);
        Group(r, WsHitGroupKind.OffHandOther, 0.5m, 466, 95, 0, 1.146948438m, 520.447925m);
        Rel(r.ExpectedDamage, 20339.072176m, "ExpectedDamage");

        Calc.FirstHitTp(105.28m, 10).Should().Be(51);
        Calc.OtherHitTp(10).Should().Be(11);
        Rel(r.ExpectedTpReturn, 112.67m, "ExpectedTpReturn");
    }

    [Fact]
    public void Example4_RudrasStorm_WithoutSneakAttack()
    {
        var r = Ok(Calc.Physical(Ex4Attacker, TargetA, Ws("Rudra's Storm"), 1500));

        Group(r, WsHitGroupKind.MainFirst, 1, 4001, 99, 0, 1.281875m, 7286.203971m);
        Group(r, WsHitGroupKind.MainOther, 0.5m, 450, 99, 0, 1.281875m, 585.352195m);
        Group(r, WsHitGroupKind.OffHandFirst, 1, 466, 95, 0, 1.146948438m, 520.447925m);
        Group(r, WsHitGroupKind.OffHandOther, 0.5m, 466, 95, 0, 1.146948438m, 520.447925m);
        Rel(r.ExpectedDamage, 8359.551956m, "ExpectedDamage");
        Rel(r.ExpectedTpReturn, 109.61m, "ExpectedTpReturn");
    }

    [Fact]
    public void Example5_LastStand_Ranged_Replicating_FotiaGorgetAndBelt_TrueShot()
    {
        var r = Ok(Calc.Physical(Ex5Attacker, TargetA, Ws("Last Stand"), 1300));

        r.EffectiveTp.Should().Be(2050);
        r.FtpFirstHit.Should().Be(3.2453125m);
        r.FtpOtherHits.Should().Be(3.2453125m);
        r.Wsc.Should().Be(297);
        Calc.WeaponRank(176, false).Should().Be(19);
        Calc.FStr2(250 - 280, 19).Should().Be(-8.5m);
        G(r, WsHitGroupKind.RangedFirst).Ratio.Should().Be(1.4m);
        Calc.PdifCap(Calc.CapClass.Marksmanship, false, 77, 0).Should().Be(3.80078125m);

        Group(r, WsHitGroupKind.RangedFirst, 1, 2481, 95, 0, 1.357894737m, 5117.583510m);
        Group(r, WsHitGroupKind.RangedOther, 1, 2481, 95, 0, 1.357894737m, 3936.602700m);
        r.HitGroups.Should().HaveCount(2);
        Rel(r.ExpectedDamage, 9054.186210m, "ExpectedDamage");

        Calc.FirstHitTp(840, 20).Should().Be(202);
        Calc.OtherHitTp(20).Should().Be(12);
        Rel(r.ExpectedTpReturn, 203.3m, "ExpectedTpReturn");
    }

    [Fact]
    public void Example6a_JishnusRadiance_UnknownCrit_ComputesWithNeutralEffect()
    {
        // Erratum P11 (was MissingData): the critRate effect is null at every TP, so it counts as +0 (the WS still crits),
        // Status Ok, one UnknownEffect warning per null value. Same numbers as 6b with wsCrit 0:
        //   crit = floor(RangedCritRate 10 + dAGI 100/10 = 10 + 0) = 20.
        //   critMix = 0.80 × Qn + 0.20 × Qn × 1.25 × 1.10 = 1.075 × 1.409210526 = 1.514901316.
        //   RangedFirst perSwing = 1143 × 1.514901316 × 1.23 × 1.20 × 0.95 = 2427.954456.
        //   RangedOther perSwing = 1143 × 1.514901316 × 1.23 × 0.95 = 2023.295380.
        //   ExpectedDamage = 2427.954456 + 2 × 2023.295380 = 6474.545217; TP return unchanged 194.75.
        var r = Ok(Calc.Physical(Ex6Attacker, TargetA, Ws("Jishnu's Radiance"), 1000));

        r.MissingFields.Should().BeEmpty();
        r.Warnings.Should().Equal("UnknownEffect:effects[critRate].byTp[0]", "UnknownEffect:effects[critRate].byTp[1]",
            "UnknownEffect:effects[critRate].byTp[2]");
        Group(r, WsHitGroupKind.RangedFirst, 1, 1143, 95, 20, 1.409210526m, 2427.954456m);
        Group(r, WsHitGroupKind.RangedOther, 2, 1143, 95, 20, 1.409210526m, 2023.295380m);
        Rel(r.ExpectedDamage, 6474.545217m, "ExpectedDamage");
        Rel(r.ExpectedTpReturn, 194.75m, "ExpectedTpReturn");
    }

    [Fact]
    public void P11_PartlyKnownEffect_IsNeutral_WarnsForEachNull()
    {
        // Backhand Blow: crit 40 / ? / ?. The whole effect is taken at +0 (crit = base 5 only), Status Ok.
        var ws = Ws("Backhand Blow");
        var r = Ok(Calc.Physical(Neutral("Hand-to-Hand") with { MainWeapon = null }, TargetA, ws, 1000));
        r.Warnings.Should().Equal("UnknownEffect:effects[critRate].byTp[1]", "UnknownEffect:effects[critRate].byTp[2]");
        // CritRate 5 + dDEX (300 − 260 = 40 → +5) + 0.
        G(r, WsHitGroupKind.MainFirst).CritRate.Should().Be(10);

        // Same as giving the effect an explicit +0.
        var zero = Ok(Calc.Physical(Neutral("Hand-to-Hand") with { MainWeapon = null }, TargetA,
            ws with { Effects = [new WsEffect(WsEffectType.CritRate, [0m, 0m, 0m])] }, 1000));
        r.ExpectedDamage.Should().Be(zero.ExpectedDamage);
        zero.Warnings.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Vorpal Blade", "Sword", "critRate")]
    [InlineData("Decimation", "Axe", "accuracy")]
    [InlineData("Apex Arrow", "Archery", "defenseIgnored")]
    public void P11_UnknownEffectValues_EqualNeutralEffect(string name, string weapon, string field)
    {
        var ws = Ws(name);
        var attacker = AttackerFor(weapon);
        var r = Ok(Calc.Physical(attacker, TargetA, ws, 2000));
        r.Warnings.Should().NotBeEmpty().And.OnlyContain(w => w.StartsWith($"UnknownEffect:effects[{field}].byTp["));
        decimal neutral = field switch { "critRate" or "accuracy" or "defenseIgnored" => 0m, _ => 1m };
        var type = field switch
        {
            "critRate" => WsEffectType.CritRate, "accuracy" => WsEffectType.Accuracy, _ => WsEffectType.DefenseIgnored,
        };
        var effects = ws.Effects.Select(e => e.Type == type ? new WsEffect(type, [neutral, neutral, neutral]) : e).ToList();
        var explicitNeutral = Ok(Calc.Physical(attacker, TargetA, ws with { Effects = effects }, 2000));
        r.ExpectedDamage.Should().Be(explicitNeutral.ExpectedDamage);
        explicitNeutral.Warnings.Should().BeEmpty();
    }

    [Fact]
    public void P11_UnknownAttackMultiplier_IsOne()
    {
        var ws = Ws("Savage Blade") with { Effects = [new WsEffect(WsEffectType.AttackMultiplier, [1.5m, null, 2m])] };
        var r = Ok(Calc.Physical(Neutral(), TargetA, ws, 1000));
        r.Warnings.Should().Equal("UnknownEffect:effects[attackMultiplier].byTp[1]");
        var plain = Ok(Calc.Physical(Neutral(), TargetA, ws with { Effects = [] }, 1000));
        r.ExpectedDamage.Should().Be(plain.ExpectedDamage);
        plain.Warnings.Should().BeEmpty();
    }

    [Fact]
    public void Example6b_JishnusRadiance_TestOnlyCritValues_RangedCrit()
    {
        // The crit values 15/20/25 are test fixtures, not BG Wiki values (spec 04 §6 6b).
        var ws = Ws("Jishnu's Radiance") with { Effects = [new WsEffect(WsEffectType.CritRate, [15m, 20m, 25m])] };
        var r = Ok(Calc.Physical(Ex6Attacker, TargetA, ws, 1000));

        r.EffectiveTp.Should().Be(1500);
        r.FtpFirstHit.Should().Be(1.75m);
        r.FtpOtherHits.Should().Be(1.75m);
        Calc.Interpolate(15m, 20m, 25m, 1500).Should().Be(17.5m);
        r.Wsc.Should().Be(264);
        Calc.WeaponRank(293, false).Should().Be(32);
        Calc.FStr2(240 - 280, 32).Should().Be(-13.5m);
        Calc.PdifCap(Calc.CapClass.ArcheryOrThrowing, false, 77, 0).Should().Be(3.55078125m);
        G(r, WsHitGroupKind.RangedFirst).Ratio.Should().Be(1.45m);
        Rel(G(r, WsHitGroupKind.RangedFirst).PdifCrit, 1.761513158m, "Qc");
        // critMix 1.604738487 checked through the engine's own landed value (F3): base × critMix × True Shot × WSD.
        Rel(G(r, WsHitGroupKind.RangedFirst).DamagePerLandedHit, 1143m * 1.604738487m * 1.23m * 1.20m, "landed (critMix)");

        Group(r, WsHitGroupKind.RangedFirst, 1, 1143, 95, 37, 1.409210526m, 2571.937802m);
        Group(r, WsHitGroupKind.RangedOther, 2, 1143, 95, 37, 1.409210526m, 2143.281502m);
        Rel(r.ExpectedDamage, 6858.500805m, "ExpectedDamage");
        Rel(r.ExpectedTpReturn, 194.75m, "ExpectedTpReturn");
    }

    [Fact]
    public void Example7_Evisceration_DualWield_Crits_MultiAttack_EightHitCap()
    {
        var r = Ok(Calc.Physical(Ex7Attacker, TargetA, Ws("Evisceration"), 1000, new WsOptions { WeaponSkillPotencyPercent = 50 }));

        r.EffectiveTp.Should().Be(1250);
        r.FtpFirstHit.Should().Be(1.25m);
        r.FtpOtherHits.Should().Be(1.25m);
        Calc.Interpolate(10m, 25m, 50m, 1250).Should().Be(13.75m);
        r.Wsc.Should().Be(190);
        Calc.FStr(260 - 280, 13).Should().Be(-2m);
        Calc.FStr(260 - 280, 16).Should().Be(-2m);
        Calc.PdifCap(Calc.CapClass.OneHanded, false, 26, 5).Should().Be(3.519140625m);
        Calc.PdifCap(Calc.CapClass.OneHanded, true, 26, 5).Should().Be(4.569140625m);
        Calc.DDexBonus(380 - 260).Should().Be(15);
        Rel(G(r, WsHitGroupKind.MainFirst).PdifCrit, 2.289550781m, "Qc main");
        Rel(G(r, WsHitGroupKind.OffHandFirst).PdifCrit, 2.128417969m, "Qc off");

        Group(r, WsHitGroupKind.MainFirst, 1, 391, 99, 43, 1.2375m, 1417.816422m);
        Group(r, WsHitGroupKind.MainOther, 4.7365m, 391, 99, 43, 1.2375m, 1181.513685m);
        Group(r, WsHitGroupKind.OffHandFirst, 1, 415, 95, 48, 1.111123242m, 1155.289396m);
        Group(r, WsHitGroupKind.OffHandOther, 0.467495m, 415, 95, 48, 1.111123242m, 1155.289396m);
        Rel(r.ExpectedDamage, 8709.437402m, "ExpectedDamage");

        Calc.FirstHitTp(123.5m, 20).Should().Be(61);
        Rel(r.ExpectedTpReturn, 179.939063m, "ExpectedTpReturn");
    }

    [Fact]
    public void Example8_HitRateAndPdifAtTheirCaps()
    {
        var r = Ok(Calc.Physical(Ex1Attacker, TargetB, Ws("Savage Blade"), 1000, Ex1Options));

        Calc.FStr(330 - 120, 18).Should().Be(26m);
        G(r, WsHitGroupKind.MainFirst).Ratio.Should().Be(5m);
        Group(r, WsHitGroupKind.MainFirst, 1, 5375, 99, 0, 3.794140625m, 34507.762043m);
        Group(r, WsHitGroupKind.MainOther, 1.4m, 482, 99, 0, 3.794140625m, 2134.112758m);
        Rel(r.ExpectedDamage, 37495.519904m, "ExpectedDamage");
    }

    [Fact]
    public void Example8b_PdifPartlyCapped()
    {
        var r = Ok(Calc.Physical(Ex1Attacker, TargetBPrime, Ws("Savage Blade"), 1000, Ex1Options));

        G(r, WsHitGroupKind.MainFirst).Ratio.Should().Be(3.75m);
        Group(r, WsHitGroupKind.MainFirst, 1, 5375, 99, 0, 3.677021383m, 33442.560896m);
        Group(r, WsHitGroupKind.MainOther, 1.4m, 482, 99, 0, 3.677021383m, 2068.236003m);
        Rel(r.ExpectedDamage, 36338.091301m, "ExpectedDamage");
    }

    // ---- Example 9: statuses (one test per row)

    private static void NoNumbers(WsResult r, WsStatus status)
    {
        r.Status.Should().Be(status);
        r.Message.Should().NotBeNullOrWhiteSpace();
        r.HitGroups.Should().BeEmpty();
        r.ExpectedDamage.Should().Be(0);
        r.EffectiveTp.Should().Be(0);
        r.ExpectedTpReturn.Should().Be(0);
    }

    [Fact]
    public void Example9_Atonement_IsUnsupported() =>
        NoNumbers(Calc.Physical(Ex1Attacker, TargetA, Ws("Atonement"), 2000), WsStatus.Unsupported);

    [Fact]
    public void Example9_SpiritsWithin_IsUnsupported() =>
        NoNumbers(Calc.Physical(Ex1Attacker, TargetA, Ws("Spirits Within"), 2000), WsStatus.Unsupported);

    [Fact]
    public void Example9_Starlight_IsNoDamage()
    {
        var club = Ex1Attacker with { MainWeapon = new WsWeapon("Club", 100, 216) };
        NoNumbers(Calc.Physical(club, TargetA, Ws("Starlight"), 1000), WsStatus.NoDamage);
    }

    [Fact]
    public void Example9_AeolianEdge_IsNotPhysical()
    {
        Ws("Aeolian Edge").Kind.Should().Be(WsKind.Magical);
        NoNumbers(Calc.Physical(Ex4Attacker, TargetA, Ws("Aeolian Edge"), 1000), WsStatus.NotPhysical);
    }

    [Fact]
    public void Example9_Onslaught_FtpNull_IsMissingData()
    {
        var axe = Ex1Attacker with { MainWeapon = new WsWeapon("Axe", 150, 276) };
        var r = Calc.Physical(axe, TargetA, Ws("Onslaught"), 1000);
        NoNumbers(r, WsStatus.MissingData);
        r.MissingFields.Should().Equal("ftp[0]", "ftp[1]", "ftp[2]");
    }

    [Fact]
    public void Example9_SavageBlade_WithGreatAxeInMain_IsWeaponMismatch()
    {
        var chango = Ex1Attacker with { MainWeapon = new WsWeapon("Great Axe", 352, 480) };
        NoNumbers(Calc.Physical(chango, TargetA, Ws("Savage Blade"), 1000), WsStatus.WeaponMismatch);
    }

    [Fact]
    public void Example9_LastStand_WithoutAmmo_IsWeaponMismatch() =>
        NoNumbers(Calc.Physical(Ex5Attacker with { Ammo = null }, TargetA, Ws("Last Stand"), 1300), WsStatus.WeaponMismatch);

    [Theory]
    [InlineData(999)]
    [InlineData(3001)]
    public void Example9_TpOutOfRange_Throws(int tp)
    {
        var act = () => Calc.Physical(Ex1Attacker, TargetA, Ws("Savage Blade"), tp);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ================================================================ §3 argument checks

    [Fact]
    public void NullArguments_Throw()
    {
        var ws = Ws("Savage Blade");
        ((Action)(() => Calc.Physical((WsAttacker)null!, TargetA, ws, 1000))).Should().Throw<ArgumentNullException>();
        ((Action)(() => Calc.Physical(Ex1Attacker, null!, ws, 1000))).Should().Throw<ArgumentNullException>();
        ((Action)(() => Calc.Physical(Ex1Attacker, TargetA, null!, 1000))).Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void InvalidOptions_Throw()
    {
        var ws = Ws("Savage Blade");
        foreach (var o in new[]
        {
            new WsOptions { WeaponSkillPotencyPercent = -1 },
            new WsOptions { SneakTrickStatMultiplier = 0 },
            new WsOptions { AttackerLevel = 0 },
            new WsOptions { AttackerLevel = 201 },
        })
        {
            ((Action)(() => Calc.Physical(Ex1Attacker, TargetA, ws, 1000, o))).Should().Throw<ArgumentOutOfRangeException>();
        }
        // Exceptions come before the status gate (§3 step 1).
        ((Action)(() => Calc.Physical(Ex1Attacker, TargetA, Ws("Atonement"), 999))).Should().Throw<ArgumentOutOfRangeException>();
    }

    // ================================================================ edge case (a): TP anchors and the 3000 cap

    private static WsAttacker Neutral(string mainType = "Sword") => new()
    {
        MainWeapon = new WsWeapon(mainType, 100, 240),
        Str = 300, Dex = 300, Vit = 300, Agi = 300, Int = 300, Mnd = 300, Chr = 300,
        Accuracy = 1200, AccuracyOffHand = 1200, Attack = 1200, AttackOffHand = 1200, CritRate = 5, TpDelayMain = 240,
    };

    [Theory]
    [InlineData(1000, 0, 1000, 4.0)]
    [InlineData(2000, 0, 2000, 10.25)]
    [InlineData(3000, 0, 3000, 13.75)]
    [InlineData(1500, 0, 1500, 7.125)]
    [InlineData(2500, 0, 2500, 12.0)]
    [InlineData(2500, 1000, 3000, 13.75)]
    [InlineData(3000, 1000, 3000, 13.75)]
    [InlineData(2999, 2, 3000, 13.75)]
    public void EdgeA_FtpInterpolatesAtAnchors_AndEffectiveTpCapsAt3000(int tp, int tpBonus, int expectedT, double expectedFtp)
    {
        var r = Ok(Calc.Physical(Neutral() with { TpBonusMelee = tpBonus }, TargetA, Ws("Savage Blade"), tp));
        r.EffectiveTp.Should().Be(expectedT);
        r.FtpFirstHit.Should().Be((decimal)expectedFtp);
        r.FtpOtherHits.Should().Be(1m);
    }

    [Theory]
    [InlineData(1000, 0, 10)]
    [InlineData(2000, 0, 25)]
    [InlineData(3000, 0, 50)]
    [InlineData(2000, 5000, 50)]
    public void EdgeA_TpScaledEffectsUseTheSameCappedTp(int tp, int tpBonus, int wsCrit)
    {
        // Evisceration crit 10/25/50; base crit 5, dDEX 300 − 260 = 40 → +5.
        var r = Ok(Calc.Physical(Neutral("Dagger") with { TpBonusMelee = tpBonus }, TargetA, Ws("Evisceration"), tp));
        G(r, WsHitGroupKind.MainFirst).CritRate.Should().Be(5 + 5 + wsCrit);
        r.FtpFirstHit.Should().Be(1.25m);
    }

    // ================================================================ edge case (b): null data / unsupported never throws

    [Fact]
    public void EdgeB_PageIncompleteEntry_ReportsMissingFields_DoesNotThrow()
    {
        // Erratum P11: a null effect value is a warning, not MissingData (was MissingData with these two fields).
        var ws = Ws("Backhand Blow"); // crit 40 / ? / ?
        ws.Flags.Should().Contain("pageIncomplete");
        var r = Ok(Calc.Physical(Neutral("Hand-to-Hand") with { MainWeapon = null }, TargetA, ws, 1000));
        r.MissingFields.Should().BeEmpty();
        r.Warnings.Should().Equal("UnknownEffect:effects[critRate].byTp[1]", "UnknownEffect:effects[critRate].byTp[2]");
    }

    [Fact]
    public void EdgeB_NullWscAndFtp_ReportsEveryMissingField()
    {
        var ws = Ws("Dagda");
        ws.Wsc.Should().BeNull();
        var r = Calc.Physical(Neutral("Club"), TargetA, ws, 1000);
        NoNumbers(r, WsStatus.MissingData);
        r.MissingFields.Should().Equal("ftp[0]", "ftp[1]", "ftp[2]", "wsc");
    }

    [Fact]
    public void EdgeB_PartlyNullFtp_ReportsOnlyTheNullAnchor()
    {
        var r = Calc.Physical(Neutral("Katana"), TargetA, Ws("Zesho Meppo"), 3000);
        NoNumbers(r, WsStatus.MissingData);
        r.MissingFields.Should().Equal("ftp[1]");
    }

    [Theory]
    [InlineData("Atonement", "Sword", WsStatus.Unsupported)]
    [InlineData("Spirits Within", "Sword", WsStatus.Unsupported)]
    [InlineData("Starlight", "Club", WsStatus.NoDamage)]
    [InlineData("Moonlight", "Club", WsStatus.NoDamage)]
    [InlineData("Myrkr", "Staff", WsStatus.NoDamage)]
    [InlineData("Dagan", "Club", WsStatus.NoDamage)]
    public void EdgeB_UnsupportedOrKindNone_StatusSaysWhy(string name, string weapon, WsStatus status)
    {
        var r = Calc.Physical(Neutral(weapon), TargetA, Ws(name), 1000);
        NoNumbers(r, status);
        r.Message.Should().Contain(name);
        r.MissingFields.Should().BeEmpty();
    }

    [Fact]
    public void EdgeB_EveryCatalogEntry_WithItsOwnWeapon_NeverThrows_AndExplainsMissingNumbers()
    {
        foreach (var ws in Catalog.All)
        {
            var r = Calc.Physical(AttackerFor(ws.WeaponType), TargetA, ws, 2000);
            if (r.Status != WsStatus.Ok)
            {
                r.Message.Should().NotBeNullOrWhiteSpace(ws.Name);
                r.ExpectedDamage.Should().Be(0, ws.Name);
            }
            (r.Status == WsStatus.MissingData).Should().Be(r.MissingFields.Count > 0, ws.Name);
        }
    }

    // ================================================================ edge case (c): hit-rate floor and caps

    private static EnemyStats Evasive(int evasion) => Enemy("Eva", 100, 1000, evasion, 300, 300);

    [Fact]
    public void EdgeC_AccuracyFarAboveEvasion_MeleeCaps_OneHanded99_OffHand95()
    {
        var a = Neutral("Dagger") with { OffWeapon = new WsWeapon("Dagger", 100, 200), DoubleAttack = 100 };
        var r = Ok(Calc.Physical(a, Evasive(0), Ws("Evisceration"), 1000));
        G(r, WsHitGroupKind.MainFirst).HitRate.Should().Be(99);
        G(r, WsHitGroupKind.MainOther).HitRate.Should().Be(99);
        G(r, WsHitGroupKind.OffHandFirst).HitRate.Should().Be(95);
        G(r, WsHitGroupKind.OffHandOther).HitRate.Should().Be(95);
    }

    [Theory]
    [InlineData("Great Sword", "Resolution")]
    [InlineData("Scythe", "Entropy")]
    [InlineData("Great Katana", "Tachi: Fudo")]
    public void EdgeC_AccuracyFarAboveEvasion_TwoHandedCap95(string type, string wsName)
    {
        var r = Ok(Calc.Physical(Neutral(type), Evasive(0), Ws(wsName), 1000));
        G(r, WsHitGroupKind.MainFirst).HitRate.Should().Be(95);
    }

    [Fact]
    public void EdgeC_AccuracyFarAboveEvasion_HandToHandBothFists99()
    {
        // Erratum P12: the second fist is one of the listed hits (MainOther), not an OffHandFirst group; cap 99 for both.
        var r = Ok(Calc.Physical(Neutral() with { MainWeapon = null, MainHandSkill = 500 }, Evasive(0), Ws("Raging Fists"), 1000));
        G(r, WsHitGroupKind.MainFirst).HitRate.Should().Be(99);
        G(r, WsHitGroupKind.MainOther).HitRate.Should().Be(99);
    }

    [Fact]
    public void EdgeC_AccuracyFarAboveEvasion_Ranged95_Sharpshot99()
    {
        var a = Ex5Attacker with { RangedAccuracy = 3000 };
        G(Ok(Calc.Physical(a, Evasive(0), Ws("Last Stand"), 1300)), WsHitGroupKind.RangedFirst).HitRate.Should().Be(95);
        G(Ok(Calc.Physical(a, Evasive(0), Ws("Last Stand"), 1300, new WsOptions { Sharpshot = true })), WsHitGroupKind.RangedOther)
            .HitRate.Should().Be(99);
    }

    [Fact]
    public void EdgeC_AccuracyFarBelowEvasion_FloorIs20_ForEverySwing()
    {
        var a = Neutral("Dagger") with { OffWeapon = new WsWeapon("Dagger", 100, 200), DoubleAttack = 100 };
        var r = Ok(Calc.Physical(a, Evasive(5000), Ws("Evisceration"), 1000));
        foreach (var g in r.HitGroups) g.HitRate.Should().Be(20, g.Kind.ToString());

        var rr = Ok(Calc.Physical(Ex5Attacker with { RangedAccuracy = 0, WeaponSkillAccuracy = 0 }, Evasive(5000), Ws("Last Stand"), 1300));
        foreach (var g in rr.HitGroups) g.HitRate.Should().Be(20, g.Kind.ToString());
    }

    [Fact]
    public void EdgeC_FirstHitBonus_Plus100_MainFirstOnly_NotOffHand_NotRanged()
    {
        // acc − eva = −200 → others 75 − 100 = −25 → 20; first hit −100 → 75 − 50 = 25.
        var a = Neutral("Dagger") with { Accuracy = 1000, AccuracyOffHand = 1000, OffWeapon = new WsWeapon("Dagger", 100, 200) };
        var r = Ok(Calc.Physical(a, Evasive(1200), Ws("Evisceration"), 1000));
        G(r, WsHitGroupKind.MainFirst).HitRate.Should().Be(25);
        G(r, WsHitGroupKind.MainOther).HitRate.Should().Be(20);
        G(r, WsHitGroupKind.OffHandFirst).HitRate.Should().Be(20);

        var rr = Ok(Calc.Physical(Ex5Attacker with { RangedAccuracy = 1000, WeaponSkillAccuracy = 0 }, Evasive(1200), Ws("Last Stand"), 1300));
        G(rr, WsHitGroupKind.RangedFirst).HitRate.Should().Be(20);
    }

    [Fact]
    public void EdgeC_HitRateHelper_ClampsAndFloorsNegativeHalves()
    {
        Calc.HitRate(1000, 1001, 0, 99).Should().Be(74);   // floor(−0.5) = −1
        Calc.HitRate(0, 100000, 0, 99).Should().Be(20);
        Calc.HitRate(100000, 0, 0, 95).Should().Be(95);
        Calc.HitRate(1000, 1000, 30, 99).Should().Be(20);  // 75 − 60 = 15 → 20
    }

    // ================================================================ edge case (d): pDIF at extreme ratios

    [Theory]
    [InlineData(0, 3.25, 4.25)]
    [InlineData(20, 3.9, 5.1)]
    public void EdgeD_VeryHighRatio_MeleeQnAndQcEqualTheirCaps_PdlRaisesBoth(int pdl, double capN, double capC)
    {
        var a = Neutral() with { Attack = 20000, Pdl = pdl };
        var r = Ok(Calc.Physical(a, TargetA, Ws("Savage Blade"), 1000));
        var g = G(r, WsHitGroupKind.MainFirst);
        g.Ratio.Should().Be(20m);
        g.PdifNonCrit.Should().Be((decimal)capN);
        g.PdifCrit.Should().Be((decimal)capC);
    }

    [Fact]
    public void EdgeD_VeryHighRatio_DamageLimitAndPdlStack()
    {
        Calc.PdifCap(Calc.CapClass.Scythe, false, 0, 0).Should().Be(4.0m);
        Calc.PdifCap(Calc.CapClass.Scythe, true, 0, 0).Should().Be(5.0m);
        Calc.PdifCap(Calc.CapClass.GreatKatana, false, 0, 0).Should().Be(3.5m);
        Calc.PdifCap(Calc.CapClass.HandToHand, true, 0, 0).Should().Be(4.5m);
        Calc.PdifCap(Calc.CapClass.TwoHanded, false, 128, 10).Should().Be((3.75m + 0.5m) * 1.1m);
    }

    [Theory]
    [InlineData(0, 3.5, 4.375)]
    [InlineData(10, 3.85, 4.8125)]
    public void EdgeD_VeryHighRatio_RangedQnIsCap_CritBypassesCap(int pdl, double capN, double qc)
    {
        var r = Ok(Calc.Physical(Ex5Attacker with { RangedAttack = 20000, Pdl = pdl, DamageLimitTrait = 0 }, TargetA, Ws("Last Stand"), 1300));
        var g = G(r, WsHitGroupKind.RangedFirst);
        g.PdifNonCrit.Should().Be((decimal)capN);
        g.PdifCrit.Should().Be((decimal)qc);
    }

    [Fact]
    public void EdgeD_VeryLowRatio_MeleeLowerLimitClampedAtZero_CritUsesWRatioPlusOne()
    {
        // ratio 0.1: LL = 0.1×1176/1024 − 448/1024 = −0.32265625, UL = 0.6, s = 0.
        // M = (0.6/0.92265625) × 0.3 = 0.195088904...; crit w 1.1: s 0.333, LL 0.825781250, UL 1.4 → M 1.112890625.
        var a = Neutral() with { Attack = 100 };
        var r = Ok(Calc.Physical(a, TargetA, Ws("Savage Blade"), 1000));
        var g = G(r, WsHitGroupKind.MainFirst);
        g.Ratio.Should().Be(0.1m);
        Rel(g.PdifNonCrit, 0.6m / 0.92265625m * 0.3m, "Qn");
        Rel(g.PdifCrit, 0.333m + 0.667m * 1.112890625m, "Qc");
    }

    [Fact]
    public void EdgeD_ZeroRatio_MeleeQnFromClampedDraw_RangedQnIsZero()
    {
        // w = 0: LL = −0.4375, UL = 0.5 → M = (0.5/0.9375) × 0.25.
        Rel(Calc.MeleeQ(0m, 3.25m), 0.5m / 0.9375m * 0.25m, "Qn at w 0");
        Calc.RangedQ(0m, 3.25m).Should().Be(0m);
        Rel(Calc.RangedQ(0.45m, 3.25m), (0.45m + 0.5m) / 2, "ranged low");
    }

    [Fact]
    public void EdgeD_RangedLimitsCrossAboveRatio3_DrawTakenBetweenSmallerAndLarger()
    {
        // c = 3.2: UL = 3.2, LL = 3.2×20/19 − 3/19 = 3.21052631...; cap 10 (no capping).
        Rel(Calc.RangedQ(3.2m, 10m), (3.2m + (3.2m * 20m / 19m - 3m / 19m)) / 2, "crossed limits");
    }

    [Fact]
    public void EdgeD_LevelCorrection_CannotMakeRatioNegative()
    {
        var a = Neutral() with { Attack = 100 };
        var r = Ok(Calc.Physical(a, TargetA, Ws("Savage Blade"), 1000, new WsOptions { AttackerLevel = 1 }));
        G(r, WsHitGroupKind.MainFirst).Ratio.Should().Be(0m);
    }

    // ================================================================ other rules worth pinning

    [Fact]
    public void MightyStrikes_ForcesEveryMeleeSwingToCrit_EvenWithoutCritEffect()
    {
        var r = Ok(Calc.Physical(Ex3Attacker, TargetA, Ws("Blade: Shun"), 2000, new WsOptions { MightyStrikes = true }));
        foreach (var g in r.HitGroups) g.CritRate.Should().Be(100, g.Kind.ToString());
    }

    [Fact]
    public void TrickAttackWithAssassin_ForcesFirstHitCrit_AddsAgi_AndGuaranteesFirstHits()
    {
        var r = Ok(Calc.Physical(Ex4Attacker, TargetA, Ws("Rudra's Storm"), 1500,
            new WsOptions { TrickAttack = true, Assassin = true, ThiefMainJob = true }));
        // F2: base 4001 + floor(AGI 300 × 1.0) = 4301; forced crit, so critMix = Qc × cdf. Qc (w 2.35):
        // LL = 2.35 × 1176/1024 − 755/1024 = 1.9615234375, UL = 2.725, M = 2.34326171875 (below the crit cap 4.3515625).
        // perSwing = 4301 × 2.34326171875 × 1.30 × 1.025 × 1.40 (WSD) × 1.00 (hit) = 18801.196720947…
        Group(r, WsHitGroupKind.MainFirst, 1, 4301, 100, 100, 1.281875m, 18801.196721m);
        G(r, WsHitGroupKind.OffHandFirst).HitRate.Should().Be(100);
        G(r, WsHitGroupKind.MainOther).CritRate.Should().Be(0);
    }

    [Fact]
    public void SneakAttack_IgnoredOnRangedWeaponSkills()
    {
        var plain = Ok(Calc.Physical(Ex5Attacker, TargetA, Ws("Last Stand"), 1300));
        var sa = Ok(Calc.Physical(Ex5Attacker, TargetA, Ws("Last Stand"), 1300,
            new WsOptions { SneakAttack = true, TrickAttack = true, ThiefMainJob = true, Assassin = true, MightyStrikes = true }));
        sa.ExpectedDamage.Should().Be(plain.ExpectedDamage);
    }

    [Fact]
    public void ConserveTp_ExpectedIs105PerProc()
    {
        var r = Ok(Calc.Physical(Ex1Attacker with { ConserveTp = 20 }, TargetA, Ws("Savage Blade"), 1000, Ex1Options));
        r.ExpectedConserveTp.Should().Be(21m);
    }

    [Fact]
    public void TpFromDelay_Boundaries()
    {
        Calc.TpFromDelay(180).Should().Be(61m);
        Calc.TpFromDelay(540).Should().Be(149m);
        Calc.TpFromDelay(630).Should().Be(154m);
        Calc.TpFromDelay(720).Should().Be(161m);
        Calc.TpFromDelay(900).Should().Be(173m);
        Calc.TpFromDelay(990).Should().Be(180m);
    }

    // ================================================================ §7: WsAttacker.From and the catalog

    private static GearSet Gear(params (GearSlot Slot, string Name)[] pieces)
    {
        var gear = new GearSet(TestData.Game);
        foreach (var (slot, name) in pieces)
        {
            var item = TestData.Game.Items.Find(name, slot);
            item.Should().NotBeNull($"item '{name}' should be allowed in {slot}");
            gear[slot] = item;
        }
        return gear;
    }

    [Fact]
    public void WsAttackerFrom_SpecO1ExampleD_ReproducesExample2Attacker()
    {
        var gear = Gear(
            (GearSlot.Main, "Chango R15"), (GearSlot.Sub, "Utu Grip"), (GearSlot.Ammo, "Knobkierrie"),
            (GearSlot.Head, "Sakpata's Helm"), (GearSlot.Body, "Sakpata's Breastplate"),
            (GearSlot.Ear1, "Moonshade Earring"), (GearSlot.Ear2, "Thrud Earring"),
            (GearSlot.Ring1, "Niqmaddu Ring"), (GearSlot.Ring2, "Regal Ring"), (GearSlot.Waist, "Sailfi Belt +1"));
        var stats = StatCalculator.Compute(CharacterBuild.Capped(Job.War, Job.Sam), gear, BuffSelection.None);
        var a = WsAttacker.From(stats, gear);

        (a.Str, a.Dex, a.Vit).Should().Be((279, 235, 279));
        a.Accuracy.Should().Be(1039);
        a.Attack.Should().Be(1581);
        a.CritRate.Should().Be(20);
        a.CritDamage.Should().Be(18);
        a.WeaponSkillDamage.Should().Be(12);
        a.Pdl.Should().Be(13);
        a.DamageLimitTrait.Should().Be(51);
        a.TpBonusMelee.Should().Be(750);
        a.TpBonusRanged.Should().Be(250);
        (a.DoubleAttack, a.TripleAttack, a.QuadAttack).Should().Be((46, 2, 3));
        a.StoreTp.Should().Be(30);
        a.MainWeapon.Should().Be(new WsWeapon("Great Axe", 352, 480));
        a.OffWeapon.Should().BeNull();
        a.TpDelayMain.Should().Be(480m);
        a.WscBonus.Should().ContainKey("DEX").WhoseValue.Should().Be(0.10m);
        a.WscBonus.Should().HaveCount(1);
        a.FtpBonus.Should().Be(0m);

        var r = Ok(Calc.Physical(stats, gear, TargetA, Ws("Upheaval"), 1500));
        r.Wsc.Should().Be(260);
        Rel(r.ExpectedDamage, 7510.837053m, "Example 2 from gear");
    }

    [Fact]
    public void WsAttackerFrom_Spec01ExampleE_ReproducesExample3Attacker()
    {
        var gear = Gear(
            (GearSlot.Main, "Heishi Shorinken R15"), (GearSlot.Sub, "Kunimitsu R30"),
            (GearSlot.Head, "Ryuo Somen +1 (Path A)"), (GearSlot.Body, "Hachiya Chainmail +3"), (GearSlot.Hands, "Malignance Gloves"),
            (GearSlot.Legs, "Hachiya Hakama +3"), (GearSlot.Feet, "Malignance Boots"),
            (GearSlot.Ear1, "Eabani Earring"), (GearSlot.Ear2, "Hattori Earring +1"), (GearSlot.Waist, "Reiki Yotai"));
        var stats = StatCalculator.Compute(CharacterBuild.Capped(Job.Nin, Job.War), gear, BuffSelection.None);
        var a = WsAttacker.From(stats, gear);

        (a.Str, a.Dex).Should().Be((318, 347));
        (a.Accuracy, a.AccuracyOffHand).Should().Be((1378, 1359));
        (a.Attack, a.AttackOffHand).Should().Be((1251, 1071));
        (a.CritRate, a.CritRateOffHand).Should().Be((18, 18));
        a.WeaponSkillDamage.Should().Be(10);
        a.Pdl.Should().Be(14);
        a.DamageLimitTrait.Should().Be(26);
        a.TpBonusMelee.Should().Be(500);
        a.DoubleAttack.Should().Be(12);
        a.StoreTp.Should().Be(57);
        a.MainWeapon.Should().Be(new WsWeapon("Katana", 166, 227));
        a.OffWeapon.Should().Be(new WsWeapon("Katana", 163, 227));
        a.TpDelayMain.Should().Be(68.1m);
        a.WscBonus.Should().BeEmpty();

        var r = Ok(Calc.Physical(stats, gear, TargetA, Ws("Blade: Shun"), 2000));
        Rel(r.ExpectedDamage, 9148.363987m, "Example 3 from gear");
    }

    [Fact]
    public void WsAttackerFrom_FotiaGorgetAndBelt_AddFtpBonus_AndWeaponSkillAccuracy()
    {
        var gear = Gear((GearSlot.Main, "Naegling"), (GearSlot.Neck, "Fotia Gorget"), (GearSlot.Waist, "Fotia Belt"));
        var stats = StatCalculator.Compute(CharacterBuild.Capped(Job.War, Job.Sam), gear, BuffSelection.None);
        var a = WsAttacker.From(stats, gear);
        a.FtpBonus.Should().Be(0.1953125m);
        a.WeaponSkillAccuracy.Should().Be(20);
        a.MainWeapon.Should().Be(new WsWeapon("Sword", 166, 240));
    }

    [Fact]
    public void WsAttackerFrom_RangedTpBonus_OnlyForRangedWeaponSkills()
    {
        var gear = Gear((GearSlot.Main, "Naegling"), (GearSlot.Ranged, "Fomalhaut R15"), (GearSlot.Ammo, "Chrono Bullet"));
        var stats = StatCalculator.Compute(CharacterBuild.Capped(Job.Cor, Job.Nin), gear, BuffSelection.None);
        var a = WsAttacker.From(stats, gear);
        int total = (int)stats[Stat.TPBonus];
        a.TpBonusMelee.Should().Be(total - 500);
        a.TpBonusRanged.Should().Be(total);
        a.RangedWeapon.Should().Be(new WsWeapon("Marksmanship", 176, 600) { ItemType = "Gun" });
        a.Ammo!.ItemType.Should().Be("Bullet");
        a.Ammo!.Damage.Should().Be(300);
        a.Ammo.Delay.Should().Be(240);
    }

    [Fact]
    public void Catalog_LoadsAll220_AndEveryCompletePhysicalEntryIsOk()
    {
        Catalog.All.Should().HaveCount(220);
        Catalog.Find("savage blade")!.Name.Should().Be("Savage Blade");
        Catalog.Find("No Such WS").Should().BeNull();

        int ok = 0;
        foreach (var ws in Catalog.All.Where(w => w.Kind == WsKind.Physical))
        {
            // Erratum P11: null effect values no longer make an entry incomplete (they warn instead).
            bool complete = ws.Ftp.All(x => x is not null) && ws.FtpReplicates is not null && ws.Hits is not null && ws.Wsc is not null;
            bool effectsKnown = ws.Effects.Where(e => e.Type != WsEffectType.Other).All(e => e.ByTp.All(x => x is not null));
            var r = Calc.Physical(AttackerFor(ws.WeaponType), TargetA, ws, 2000);
            if (complete)
            {
                r.Status.Should().Be(WsStatus.Ok, $"{ws.Name}: {r.Message}");
                r.ExpectedDamage.Should().BePositive(ws.Name);
                (r.Warnings.Count == 0).Should().Be(effectsKnown, ws.Name);
                ok++;
            }
            else r.Status.Should().Be(WsStatus.MissingData, ws.Name);
        }
        ok.Should().BeGreaterThan(100);
    }

    /// <summary>A neutral attacker holding a weapon of the given type (ranged types get ammo too).</summary>
    private static WsAttacker AttackerFor(string weaponType) => weaponType switch
    {
        "Archery" or "Marksmanship" => Neutral() with
        {
            RangedWeapon = new WsWeapon(weaponType, 200, 500) { ItemType = weaponType == "Archery" ? "Bow" : "Gun" },
            Ammo = new WsWeapon(weaponType, 50, 100) { ItemType = weaponType == "Archery" ? "Arrow" : "Bullet" },
            RangedAccuracy = 1200, RangedAttack = 1200,
        },
        "Hand-to-Hand" => Neutral() with { MainWeapon = new WsWeapon("Hand-to-Hand", 100, 96), MainHandSkill = 500 },
        _ => Neutral(weaponType),
    };

    // ================================================================ fix round 1: erratum P8 (hand-computed rule tests)

    [Fact]
    public void P8_HandToHand_DamageRank_NoExtraFistHit_P12()
    {
        // Raging Fists: ftp [1.0, 2.1875, 3.75] replicating, 5 hits, WSC STR 0.3 / DEX 0.3. Test copy adds critRate 10/10/10.
        // H2H weapon DMG 30, MainHandSkill 500, Target A.
        //   D = 30 + 3 + floor(500 × 0.11) = 33 + 55 = 88;  R = floor((30 + 3)/9) = 3 → fSTR cap [−3, 11]
        //   ΔSTR = 300 − 280 = 20 → (20 + 4)/4 = 6;  WSC = floor(300×0.3 + 300×0.3) = 180;  T = 1000 → fTP 1.0 (both)
        //   base = floor((88 + 6 + 180) × 1.0) = 274
        //   Off-hand stats are 0 and must not be used.
        //   hit: first 1300 → 75 + 150 → 99; others 1200 → 175 → 99
        //   crit: dDEX 300 − 260 = 40 → +5; floor(5 + 5 + 10) = 20
        //   ratio 1200/1000 = 1.2, H2H caps 3.5 / 4.5: Qn = 1.1469484375, Qc = 2.18212890625
        //   critMix = 0.8 × 1.1469484375 + 0.2 × 2.18212890625 × 1.0 = 1.35398453125
        //   landed = 274 × 1.35398453125 × 1.025 = 380.2665556015625; perSwing × 0.99 = 376.463890045547
        // Erratum P12 (was: + one second-fist hit with its own DA proc, counts 1 / 4.2 / 1 / 0.2, damage 2409.36889629150,
        // TP 192.06): the 5 listed hits already include the second fist, so there are no off-hand groups.
        //   counts: 5 WS hits, room 3; one proc point (first hit), DA 20% → MainOther = 4 + 0.2 = 4.2
        //   ExpectedDamage = (1 + 4.2) × 376.463890045547 = 1957.61222823684
        //   TP: delay 240 (already halved) → floor(75.667) = 75; others 10: 0.99×75 + 4.2×0.99×10 = 115.83
        var ws = Ws("Raging Fists") with { Effects = [new WsEffect(WsEffectType.CritRate, [10m, 10m, 10m])] };
        var a = Neutral() with
        {
            MainWeapon = new WsWeapon("Hand-to-Hand", 30, 96), MainHandSkill = 500, DoubleAttack = 20,
            AccuracyOffHand = 0, AttackOffHand = 0, CritRateOffHand = 0, TpDelayMain = 240,
        };
        var r = Ok(Calc.Physical(a, TargetA, ws, 1000));

        Calc.WeaponRank(30, true).Should().Be(3);
        Group(r, WsHitGroupKind.MainFirst, 1, 274, 99, 20, 1.1469484375m, 376.463890045547m);
        Group(r, WsHitGroupKind.MainOther, 4.2m, 274, 99, 20, 1.1469484375m, 376.463890045547m);
        G(r, WsHitGroupKind.MainFirst).PdifCrit.Should().Be(2.18212890625m);
        r.HitGroups.Should().NotContain(g => g.Kind == WsHitGroupKind.OffHandFirst || g.Kind == WsHitGroupKind.OffHandOther);
        Rel(r.ExpectedSwings, 5.2m, "ExpectedSwings");
        Rel(r.ExpectedDamage, 1957.61222823684m, "ExpectedDamage");
        Rel(r.ExpectedTpReturn, 115.83m, "ExpectedTpReturn");
    }

    [Fact]
    public void P12_AsuranFists_EightListedHits_NoFistHit_NoRoomForExtras()
    {
        // Asuran Fists lists 8 hits (BG Wiki "eight hits"); with DA 100 the extra would be a 9th swing: the 8-hit cap drops it,
        // and P12 adds no second-fist hit. Swings = 1 + 7 = 8 exactly.
        var a = Neutral() with { MainWeapon = new WsWeapon("Hand-to-Hand", 30, 96), MainHandSkill = 500, DoubleAttack = 100 };
        var r = Ok(Calc.Physical(a, TargetA, Ws("Asuran Fists"), 1000));
        G(r, WsHitGroupKind.MainFirst).ExpectedCount.Should().Be(1);
        G(r, WsHitGroupKind.MainOther).ExpectedCount.Should().Be(7);
        r.HitGroups.Should().HaveCount(2);
        r.ExpectedSwings.Should().Be(8);
    }

    [Fact]
    public void P12_HandToHand_IgnoresAHandBuiltOffWeapon()
    {
        // Dual Wield's extra hit needs an off-hand weapon and a non-H2H main; an H2H main with OffWeapon set gets no extra hit.
        var plain = Neutral() with { MainWeapon = new WsWeapon("Hand-to-Hand", 30, 96), MainHandSkill = 500 };
        var withOff = plain with { OffWeapon = new WsWeapon("Dagger", 100, 200) };
        var a = Ok(Calc.Physical(plain, TargetA, Ws("Raging Fists"), 1000));
        var b = Ok(Calc.Physical(withOff, TargetA, Ws("Raging Fists"), 1000));
        b.ExpectedDamage.Should().Be(a.ExpectedDamage);
        b.ExpectedSwings.Should().Be(5);
    }

    [Fact]
    public void P8_HandToHand_UnarmedDamageUsesSkill()
    {
        // Unarmed: D = 0 + 3 + floor(500 × 0.11) = 58, R = floor(3/9) = 0 → fSTR cap [−1, 8]: ΔSTR 20 → 6.
        // Raging Fists at T 1000: base = floor((58 + 6 + 180) × 1.0) = 244.
        var r = Ok(Calc.Physical(Neutral() with { MainWeapon = null, MainHandSkill = 500 }, TargetA, Ws("Raging Fists"), 1000));
        Calc.WeaponRank(0, true).Should().Be(0);
        G(r, WsHitGroupKind.MainFirst).BaseDamage.Should().Be(244);
        // Erratum P12: no second-fist group (was OffHandFirst base 244); the other listed hits carry the same base.
        G(r, WsHitGroupKind.MainOther).BaseDamage.Should().Be(244);
    }

    [Fact]
    public void P8_HandToHand_WsAttackerFrom_HalvesTpDelay_AndExcludesHaste()
    {
        // WAR/SAM, nothing in Main (unarmed H2H, no Martial Arts), Sailfi Belt +1 (Gear Haste 9).
        // Uncapped(DelayMain) = 480 × (1 − 0.09) = 436.8; TpDelayMain = 436.8 / (1 − 0.09) / 2 = 240.
        var gear = Gear((GearSlot.Waist, "Sailfi Belt +1"));
        var stats = StatCalculator.Compute(CharacterBuild.Capped(Job.War, Job.Sam), gear, BuffSelection.None);
        stats[Stat.HasteTotal].Should().BeApproximately(9, 1e-9);
        stats.Uncapped(Stat.DelayMain).Should().BeApproximately(436.8, 1e-9);
        var a = WsAttacker.From(stats, gear);
        a.MainWeapon.Should().BeNull();
        a.TpDelayMain.Should().Be(240m);
    }

    [Fact]
    public void P8_AccuracyEffect_FlooredAndAddedToEveryHit()
    {
        // Test copy of Savage Blade with accuracy byTp [10, 15.5, 21]: at T 1500 → 12.75 → wsAcc 12.
        // (Flooring cannot change a hit rate: floor((n + f)/2) = floor(n/2) for an integer n and 0 ≤ f < 1;
        //  so the observable rule is "+12 on every hit".)  Evasion 1100:
        //   MainFirst 1000 + 100 + 12 = 1112 → 75 + 6 = 81; MainOther 1012 → 75 − 44 = 31; off hand 990 + 12 = 1002 → 75 − 49 = 26.
        //   Without the effect: 75 / 25 / 20.
        var ws = Ws("Savage Blade") with { Effects = [new WsEffect(WsEffectType.Accuracy, [10m, 15.5m, 21m])] };
        var a = Neutral() with { Accuracy = 1000, AccuracyOffHand = 990, OffWeapon = new WsWeapon("Sword", 100, 240) };
        var r = Ok(Calc.Physical(a, Evasive(1100), ws, 1500));
        G(r, WsHitGroupKind.MainFirst).HitRate.Should().Be(81);
        G(r, WsHitGroupKind.MainOther).HitRate.Should().Be(31);
        G(r, WsHitGroupKind.OffHandFirst).HitRate.Should().Be(26);
    }

    [Fact]
    public void P8_DefenseIgnored_FloorsDefenseAfterTheFraction()
    {
        // Test copy with defenseIgnored [0.1, 0.2, 0.3]; T 1000 → 0.1. Defense 1001:
        //   defense' = floor(1001 × 0.9) = floor(900.9) = 900 → ratio = 1200/900 (not 1200/900.9).
        var ws = Ws("Savage Blade") with { Effects = [new WsEffect(WsEffectType.DefenseIgnored, [0.1m, 0.2m, 0.3m])] };
        var r = Ok(Calc.Physical(Neutral(), Enemy("Def", 100, 1001, 1000, 280, 260), ws, 1000));
        G(r, WsHitGroupKind.MainFirst).Ratio.Should().Be(1200m / 900m);
        G(r, WsHitGroupKind.MainOther).Ratio.Should().Be(1200m / 900m);
    }

    [Fact]
    public void P1_DefenseZero_Melee_RatioMaxValue_PdifAtCaps()
    {
        // defenseIgnored 1.0 → defense' = 0 → ratio +∞: Ratio = decimal.MaxValue, Qn = cap 3.25, Qc = crit cap 4.25 (1H, DL 0, PDL 0).
        var ws = Ws("Savage Blade") with { Effects = [new WsEffect(WsEffectType.DefenseIgnored, [1m, 1m, 1m])] };
        var r = Ok(Calc.Physical(Neutral(), TargetA, ws, 1000));
        foreach (var g in r.HitGroups)
        {
            g.Ratio.Should().Be(decimal.MaxValue);
            g.PdifNonCrit.Should().Be(3.25m);
            g.PdifCrit.Should().Be(4.25m);
        }
        r.ExpectedDamage.Should().BePositive();
    }

    [Fact]
    public void P1_DefenseZero_Ranged_PdifIsCap_CritIsCapTimes125()
    {
        // Ex5 attacker: Marksmanship cap (3.5 + 77/256) × 1 = 3.80078125; crit = 3.80078125 × 1.25 = 4.7509765625.
        var ws = Ws("Last Stand") with { Effects = [new WsEffect(WsEffectType.DefenseIgnored, [1m, 1m, 1m])] };
        var r = Ok(Calc.Physical(Ex5Attacker, TargetA, ws, 1300));
        var g = G(r, WsHitGroupKind.RangedFirst);
        g.Ratio.Should().Be(decimal.MaxValue);
        g.PdifNonCrit.Should().Be(3.80078125m);
        g.PdifCrit.Should().Be(4.7509765625m);
    }

    [Fact]
    public void P8_OffHandWeaponRank_CapsOffHandFStr()
    {
        // Main Sword DMG 100 (R 11 → fSTR cap 19), off Sword DMG 160 (R 17 → cap 25). STR 370 vs VIT 280: ΔSTR 90 → 94/4 = 23.5.
        //   main fSTR = min(23.5, 19) = 19; off fSTR = 23.5.  WSC = floor(370×0.5 + 300×0.5) = 335.  T 1000: fTP 4.0 / 1.0.
        //   MainFirst = floor((100 + 19 + 335) × 4) = 1816; MainOther = 454; off = floor((160 + 23.5 + 335) × 1) = floor(518.5) = 518.
        //   (Swapped ranks would give 1834 / 458 / 514.)
        var a = Neutral() with { Str = 370, OffWeapon = new WsWeapon("Sword", 160, 240) };
        var r = Ok(Calc.Physical(a, TargetA, Ws("Savage Blade"), 1000));
        G(r, WsHitGroupKind.MainFirst).BaseDamage.Should().Be(1816);
        G(r, WsHitGroupKind.MainOther).BaseDamage.Should().Be(454);
        G(r, WsHitGroupKind.OffHandFirst).BaseDamage.Should().Be(518);
    }

    // ================================================================ fix round 1: erratum P2 (ammunition)

    [Theory]
    [InlineData("Archery", "Bow", "Arrow", true)]
    [InlineData("Archery", null, "Arrow", true)]
    [InlineData("Archery", "Bow", "Bullet", false)]
    [InlineData("Archery", "Bow", null, false)]
    [InlineData("Marksmanship", "Gun", "Bullet", true)]
    [InlineData("Marksmanship", "Gun", "Bolt", false)]
    [InlineData("Marksmanship", "Crossbow", "Bolt", true)]
    [InlineData("Marksmanship", "Crossbow", "Bullet", false)]
    [InlineData("Marksmanship", null, "Bullet", true)]
    [InlineData("Marksmanship", null, "Bolt", true)]
    [InlineData("Marksmanship", "Gun", "Arrow", false)]
    [InlineData("Marksmanship", "Gun", null, false)]
    public void P2_AmmoMustMatchTheRangedWeapon(string weaponType, string? rangedType, string? ammoType, bool fits)
    {
        Calc.AmmoFits(weaponType, rangedType, ammoType).Should().Be(fits);
        var ws = Ws(weaponType == "Archery" ? "Jishnu's Radiance" : "Last Stand") with { Effects = [] };
        var a = Ex5Attacker with
        {
            RangedWeapon = new WsWeapon(weaponType, 200, 500) { ItemType = rangedType },
            Ammo = new WsWeapon(weaponType, 50, 100) { ItemType = ammoType },
        };
        Calc.Physical(a, TargetA, ws, 1300).Status.Should().Be(fits ? WsStatus.Ok : WsStatus.WeaponMismatch);
    }

    [Theory]
    [InlineData("Fomalhaut R15", "Chrono Bullet", WsStatus.Ok)]
    [InlineData("Fomalhaut R15", "Knobkierrie", WsStatus.WeaponMismatch)]
    [InlineData("Fomalhaut R15", "Divine Arrow", WsStatus.WeaponMismatch)]
    [InlineData("Fomalhaut R15", "Quelling Bolt", WsStatus.WeaponMismatch)]
    [InlineData("Gastraphetes R15", "Quelling Bolt", WsStatus.Ok)]
    [InlineData("Gastraphetes R15", "Chrono Bullet", WsStatus.WeaponMismatch)]
    public void P2_FromGear_LastStandChecksTheAmmoItem(string ranged, string ammo, WsStatus expected)
    {
        var gear = Gear((GearSlot.Main, "Naegling"), (GearSlot.Ranged, ranged), (GearSlot.Ammo, ammo));
        var stats = StatCalculator.Compute(CharacterBuild.Capped(Job.Cor, Job.Nin), gear, BuffSelection.None);
        Calc.Physical(stats, gear, TargetA, Ws("Last Stand"), 2000).Status.Should().Be(expected);
    }

    [Theory]
    [InlineData("Chrono Bullet", "Bullet")]     // Type "Bullet"
    [InlineData("Divine Arrow", "Arrow")]       // no Type: last word of the name
    [InlineData("Divine Bolt", "Bolt")]
    [InlineData("Knobkierrie", null)]           // Type "Ammo": not ammunition
    public void P2_AmmoItemType_FromTypeOrName(string name, string? expected)
    {
        var item = TestData.Game.Items.Find(name, GearSlot.Ammo);
        item.Should().NotBeNull();
        WsAttacker.ItemTypeOf(item!).Should().Be(expected);
    }

    // ================================================================ fix round 1: erratum P7, P9, F6

    [Fact]
    public void P7_Catalog_NoEntryHasTwoEffectsOfTheSameType()
    {
        foreach (var ws in Catalog.All)
            ws.Effects.Select(e => e.Type).Should().OnlyHaveUniqueItems(ws.Name);
    }

    [Fact]
    public void P9_FirstHitRateAndBaseTimesPdif_Example1()
    {
        // Example 1: MainFirst hit 99 → 0.99; no crit → base × Qn = 5236 × 1.4375 = 7526.75 (before 1.025, WSD 1.45, potency 1.15).
        var r = Ok(Calc.Physical(Ex1Attacker, TargetA, Ws("Savage Blade"), 1000, Ex1Options));
        r.FirstHitRate.Should().Be(0.99m);
        r.FirstHitBaseTimesPdif.Should().Be(7526.75m);
    }

    [Fact]
    public void P9_FirstHitBaseTimesPdif_IsCritWeighted_Example7_AndExcludesTrueShot_Example5()
    {
        // Example 7: base 391 × critMix main 1.985233887 (= 0.57 × 1.2375 + 0.43 × 2.289550781 × 1.30) = 776.226450; hit 99.
        var r7 = Ok(Calc.Physical(Ex7Attacker, TargetA, Ws("Evisceration"), 1000, new WsOptions { WeaponSkillPotencyPercent = 50 }));
        r7.FirstHitRate.Should().Be(0.99m);
        Rel(r7.FirstHitBaseTimesPdif, 776.226450m, "Ex7");
        // Example 5: base 2481 × Qn 1.357894737 = 3368.936842 (True Shot 1.23 and WSD excluded); hit 95.
        var r5 = Ok(Calc.Physical(Ex5Attacker, TargetA, Ws("Last Stand"), 1300));
        r5.FirstHitRate.Should().Be(0.95m);
        Rel(r5.FirstHitBaseTimesPdif, 3368.936842m, "Ex5");
        // Not Ok → 0.
        var bad = Calc.Physical(Ex1Attacker, TargetA, Ws("Atonement"), 1000);
        (bad.FirstHitRate, bad.FirstHitBaseTimesPdif).Should().Be((0m, 0m));
    }

    [Fact]
    public void F6_HandBuiltInputs_ReportInsteadOfThrowing()
    {
        var sb = Ws("Savage Blade");
        var noLists = Calc.Physical(Neutral(), TargetA, sb with { Ftp = null!, Effects = null! }, 1000);
        noLists.Status.Should().Be(WsStatus.MissingData);
        noLists.MissingFields.Should().Equal("ftp[0]", "ftp[1]", "ftp[2]", "effects");

        var zeroHits = Calc.Physical(Neutral(), TargetA, sb with { Hits = 0 }, 1000);
        zeroHits.Status.Should().Be(WsStatus.MissingData);
        zeroHits.MissingFields.Should().Equal("hits");

        // A negative TP Bonus cannot push T below 1000.
        var neg = Ok(Calc.Physical(Neutral() with { TpBonusMelee = -500 }, TargetA, sb, 1200));
        neg.EffectiveTp.Should().Be(1000);
        neg.FtpFirstHit.Should().Be(4.0m);

        // A negative TP delay is treated as 0: g(0) = 61 − 180 × 63/360 = 29.5 → 29.
        var d = Ok(Calc.Physical(Neutral() with { TpDelayMain = -50 }, TargetA, sb, 1000));
        Rel(d.ExpectedTpReturn, 0.99m * 29 + 0.99m * 10, "TP with delay 0");
    }

    // ================================================================ fix round 1: erratum P9 (revised), physical part of hybrids

    [Fact]
    public void P9_PhysicalPartOfHybrid_Melee_TachiJinpu()
    {
        // Tachi: Jinpu (hybrid, Great Katana): ftp [0.5, 1.5, 2.5], not replicating, 2 hits, WSC STR 0.3.
        // Neutral GK attacker (DMG 100), tp 2000, TP Bonus 0 → T 2000 → fTP 1.5.
        //   WSC = floor(300 × 0.3) = 90; R = floor(100/9) = 11; ΔSTR 300 − 280 = 20 → (20 + 4)/4 = 6 (cap 19)
        //   first base = floor((100 + 6 + 90) × 1.5) = 294
        //   first hit: 1200 + 100 = 1300 vs 1000 → 75 + 150 = 225 → GK cap 95 → FirstHitRate 0.95
        //   ratio 1200/1000 = 1.2 → Qn = 0.333 + 0.667 × 1.2203125 = 1.1469484375 (cap 3.5 not reached); no crit effect → c = 0
        //   FirstHitBaseTimesPdif = 294 × 1.1469484375 = 337.202840625
        var r = Ok(Calc.PhysicalPartOfHybrid(Neutral("Great Katana"), TargetA, Ws("Tachi: Jinpu"), 2000));
        r.FirstHitRate.Should().Be(0.95m);
        r.FirstHitBaseTimesPdif.Should().Be(337.202840625m);
        G(r, WsHitGroupKind.MainFirst).BaseDamage.Should().Be(294);
        G(r, WsHitGroupKind.MainOther).ExpectedCount.Should().Be(1m);

        // Physical(...) still refuses the hybrid.
        Calc.Physical(Neutral("Great Katana"), TargetA, Ws("Tachi: Jinpu"), 2000).Status.Should().Be(WsStatus.NotPhysical);
    }

    [Fact]
    public void P9_PhysicalPartOfHybrid_Ranged_HotShot()
    {
        // Hot Shot (hybrid, Marksmanship): ftp [0.5, 1.55, 2.1], 1 hit, WSC AGI 0.7. Example 5 attacker, tp 1300.
        //   T = 1300 + 750 = 2050 → fTP = 1.55 + 0.05 × 0.55 = 1.5775; + FtpBonus 0.1953125 = 1.7728125
        //   WSC = floor(350 × 0.7) = 245; D = 176 + 300 = 476; fSTR2 = −8.5 (as Example 5)
        //   base = floor((476 − 8.5 + 245) × 1.7728125) = floor(1263.12890625) = 1263
        //   hit: 1300 + 20 = 1320 → 75 + 160 → ranged cap 95 → FirstHitRate 0.95
        //   Qn (ratio 1.4) = (25/19 + 1.4)/2 = 129/95; no crit effect; True Shot and WSD excluded
        //   FirstHitBaseTimesPdif = 1263 × 129/95 = 162927/95 = 1715.0210526315…
        var r = Ok(Calc.PhysicalPartOfHybrid(Ex5Attacker, TargetA, Ws("Hot Shot"), 1300));
        r.FirstHitRate.Should().Be(0.95m);
        Rel(r.FirstHitBaseTimesPdif, 162927m / 95m, "Hot Shot first hit");
        G(r, WsHitGroupKind.RangedFirst).BaseDamage.Should().Be(1263);
        r.HitGroups.Should().HaveCount(1);
    }

    [Fact]
    public void P9_PhysicalPartOfHybrid_MagicalOrPhysicalWs_IsNotPhysical()
    {
        NoNumbers(Calc.PhysicalPartOfHybrid(Ex4Attacker, TargetA, Ws("Aeolian Edge"), 1000), WsStatus.NotPhysical);
        NoNumbers(Calc.PhysicalPartOfHybrid(Ex1Attacker, TargetA, Ws("Savage Blade"), 1000), WsStatus.NotPhysical);
        // The rest of the gate is shared: Atonement stays Unsupported, TP is validated.
        NoNumbers(Calc.PhysicalPartOfHybrid(Ex1Attacker, TargetA, Ws("Atonement"), 1000), WsStatus.Unsupported);
        ((Action)(() => Calc.PhysicalPartOfHybrid(Ex1Attacker, TargetA, Ws("Tachi: Jinpu"), 999))).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void P9_PhysicalPartOfHybrid_FromGear_MatchesTheAttackerOverload()
    {
        var gear = Gear((GearSlot.Main, "Naegling"), (GearSlot.Ranged, "Fomalhaut R15"), (GearSlot.Ammo, "Chrono Bullet"));
        var stats = StatCalculator.Compute(CharacterBuild.Capped(Job.Cor, Job.Nin), gear, BuffSelection.None);
        var a = Calc.PhysicalPartOfHybrid(stats, gear, TargetA, Ws("Hot Shot"), 2000);
        var b = Calc.PhysicalPartOfHybrid(WsAttacker.From(stats, gear), TargetA, Ws("Hot Shot"), 2000);
        a.Status.Should().Be(WsStatus.Ok);
        a.ExpectedDamage.Should().Be(b.ExpectedDamage);
        a.FirstHitBaseTimesPdif.Should().Be(b.FirstHitBaseTimesPdif);
    }

    // ================================================================ erratum P14 — WsHitGroup.AttackCapped

    private static EnemyStats Def1000 => Enemy("Def 1000", 135, 1000, 1000, 280, 260);

    private static WsResult SavageBladeAt(int attack, int pdl) =>
        Ok(Calc.Physical(Ex1Attacker with { Attack = attack, Pdl = pdl, DamageLimitTrait = 0 }, Def1000, Ws("Savage Blade"), 1000));

    [Theory]
    [InlineData(3625, 0, "3.625", true)]   // LL 3.25 ≥ 3.25 and LL(4.625) 4.25 ≥ 4.25
    [InlineData(3600, 0, "3.6", false)]    // LL 3.225 < 3.25
    [InlineData(4000, 10, "4.0", false)]   // LL 3.625 ≥ 3.575, but LL(5.0) 4.625 < 4.675
    [InlineData(4050, 10, "4.05", true)]   // LL(5.05) 4.675 ≥ 4.675
    public void P14_WorkedCheck_Melee1H_AttackCapped(int attack, int pdl, string cRatio, bool capped)
    {
        decimal w = decimal.Parse(cRatio, System.Globalization.CultureInfo.InvariantCulture);
        decimal capN = Calc.PdifCap(Calc.CapClass.OneHanded, false, 0, pdl), capC = Calc.PdifCap(Calc.CapClass.OneHanded, true, 0, pdl);
        capN.Should().Be(pdl == 0 ? 3.25m : 3.575m);
        capC.Should().Be(pdl == 0 ? 4.25m : 4.675m);
        Calc.MeleeAttackCapped(w, capN, capC).Should().Be(capped);

        var r = SavageBladeAt(attack, pdl);
        foreach (var g in r.HitGroups)
        {
            g.Ratio.Should().Be(w);
            g.AttackCapped.Should().Be(capped, $"{g.Kind} at cRatio {w}");
        }
    }

    [Fact]
    public void P14_AttackCapped_ChangesNoDamage()
    {
        var r = SavageBladeAt(3625, 0);
        var g = G(r, WsHitGroupKind.MainFirst);
        g.PdifNonCrit.Should().Be(3.25m);
        g.PdifCrit.Should().Be(4.25m);
    }

    [Fact]
    public void P14_Ranged_AttackCapped_WhenMinOfLimitsReachesCap()
    {
        // Marksmanship, DL 77, PDL 0: cap = 3.5 + 77/256 = 3.80078125. Above cRatio 3 min(LL, UL) = UL = cRatio.
        Calc.RangedAttackCapped(3.9m, 3.80078125m).Should().BeTrue();
        Calc.RangedAttackCapped(3.7m, 3.80078125m).Should().BeFalse();

        var high = Ok(Calc.Physical(Ex5Attacker with { RangedAttack = 3900 }, Def1000, Ws("Last Stand"), 1300));
        high.HitGroups.Should().OnlyContain(g => g.AttackCapped);
        var low = Ok(Calc.Physical(Ex5Attacker with { RangedAttack = 3700 }, Def1000, Ws("Last Stand"), 1300));
        low.HitGroups.Should().OnlyContain(g => !g.AttackCapped);
        Ok(Calc.Physical(Ex5Attacker, TargetA, Ws("Last Stand"), 1300)).HitGroups.Should().OnlyContain(g => !g.AttackCapped); // cRatio 1.4
    }

    [Fact]
    public void P14_DefenseZeroOrLess_AttackCapped()
    {
        var r = Ok(Calc.Physical(Ex1Attacker, Enemy("No defense", 135, 0, 1000, 280, 260), Ws("Savage Blade"), 1000));
        r.HitGroups.Should().NotBeEmpty().And.OnlyContain(g => g.AttackCapped);
        var rr = Ok(Calc.Physical(Ex5Attacker, Enemy("No defense", 135, 0, 1000, 280, 260), Ws("Last Stand"), 1300));
        rr.HitGroups.Should().NotBeEmpty().And.OnlyContain(g => g.AttackCapped);
    }

    // ================================================================ erratum P15 — Climactic Flourish

    private static WsOptions Climactic => new() { ClimacticFlourish = true, ClimacticDamagePercent = 31 };

    [Fact]
    public void P15_WorkedCheck_RudrasStorm_ClimacticFlourish()
    {
        var r = Ok(Calc.Physical(Ex4Attacker with { Chr = 250 }, TargetA, Ws("Rudra's Storm"), 1500, Climactic));

        Group(r, WsHitGroupKind.MainFirst, 1, 4126, 99, 100, 1.281875m, 23391.160287m);
        Rel(G(r, WsHitGroupKind.MainFirst).PdifCrit, 2.343261719m, "Qc main");
        Group(r, WsHitGroupKind.MainOther, 0.5m, 450, 99, 0, 1.281875m, 585.352195m);
        Group(r, WsHitGroupKind.OffHandFirst, 1, 466, 95, 0, 1.146948438m, 520.447925m);
        Group(r, WsHitGroupKind.OffHandOther, 0.5m, 466, 95, 0, 1.146948438m, 520.447925m);
        Rel(r.ExpectedDamage, 24464.508272m, "ExpectedDamage");
        Rel(r.ExpectedTpReturn, 109.61m, "ExpectedTpReturn");
    }

    [Fact]
    public void P15_WithSneakAttack_Throws()
    {
        var ws = Ws("Rudra's Storm");
        foreach (var o in new[]
        {
            Climactic with { SneakAttack = true },
            Climactic with { SneakAttack = true, ThiefMainJob = true },
            Climactic with { SneakAttack = true, TrickAttack = true, ThiefMainJob = true },
        })
        {
            ((Action)(() => Calc.Physical(Ex4Attacker, TargetA, ws, 1500, o))).Should().Throw<ArgumentException>();
        }
    }

    [Fact]
    public void P15_WithTrickAttack_BothApply()
    {
        // Example 4 inputs, Chr 250, THF main: base 4001 + floor(250 × 0.5) + floor(300 × 1.0) = 4426; TA: MainFirst and
        // OffHandFirst hit 100; crit 100; perSwing 4426 × (2.343261719 × 1.30) × 1.025 × 1.40 × 1.31 × 1.00 = 25345.377045.
        var r = Ok(Calc.Physical(Ex4Attacker with { Chr = 250 }, TargetA, Ws("Rudra's Storm"), 1500,
            Climactic with { TrickAttack = true, ThiefMainJob = true }));

        Group(r, WsHitGroupKind.MainFirst, 1, 4426, 100, 100, 1.281875m, 25345.377045m);
        Group(r, WsHitGroupKind.MainOther, 0.5m, 450, 99, 0, 1.281875m, 585.352195m);
        Group(r, WsHitGroupKind.OffHandFirst, 1, 466, 100, 0, 1.146948438m, 547.839921m);
        Group(r, WsHitGroupKind.OffHandOther, 0.5m, 466, 95, 0, 1.146948438m, 520.447925m);
        Rel(r.ExpectedDamage, 26446.117026m, "ExpectedDamage");
        Rel(r.ExpectedTpReturn, 112.67m, "ExpectedTpReturn");
    }

    [Fact]
    public void P15_NegativeClimacticDamagePercent_Throws()
    {
        ((Action)(() => Calc.Physical(Ex4Attacker, TargetA, Ws("Rudra's Storm"), 1500, Climactic with { ClimacticDamagePercent = -1 })))
            .Should().Throw<ArgumentException>();
        ((Action)(() => Calc.Physical(Ex4Attacker, TargetA, Ws("Rudra's Storm"), 1500, new WsOptions { ClimacticDamagePercent = -1 })))
            .Should().Throw<ArgumentException>();
    }

    [Fact]
    public void P15_RangedWeaponSkill_Unaffected()
    {
        var plain = Ok(Calc.Physical(Ex5Attacker with { Chr = 250 }, TargetA, Ws("Last Stand"), 1300));
        var cf = Ok(Calc.Physical(Ex5Attacker with { Chr = 250 }, TargetA, Ws("Last Stand"), 1300, Climactic));
        cf.ExpectedDamage.Should().Be(plain.ExpectedDamage);
        cf.ExpectedTpReturn.Should().Be(plain.ExpectedTpReturn);
        cf.HitGroups.Should().BeEquivalentTo(plain.HitGroups);
        Rel(cf.ExpectedDamage, 9054.186210m, "ExpectedDamage");
    }

    [Fact]
    public void P15_Defaults_LeaveResultsUnchanged()
    {
        WsOptions.Default.ClimacticFlourish.Should().BeFalse();
        WsOptions.Default.ClimacticDamagePercent.Should().Be(0m);
        var explicitOff = new WsOptions { ClimacticFlourish = false, ClimacticDamagePercent = 0 };
        foreach (var (attacker, name, tp) in new (WsAttacker, string, int)[]
        {
            (Ex1Attacker with { Chr = 250 }, "Savage Blade", 1000),
            (Ex2Attacker with { Chr = 250 }, "Upheaval", 1500),
            (Ex3Attacker with { Chr = 250 }, "Blade: Shun", 2000),
            (Ex4Attacker with { Chr = 250 }, "Rudra's Storm", 1500),
            (Ex5Attacker with { Chr = 250 }, "Last Stand", 1300),
            (Ex7Attacker with { Chr = 250 }, "Evisceration", 1000),
        })
        {
            var d = Ok(Calc.Physical(attacker, TargetA, Ws(name), tp));
            var e = Ok(Calc.Physical(attacker, TargetA, Ws(name), tp, explicitOff));
            e.ExpectedDamage.Should().Be(d.ExpectedDamage, name);
            e.ExpectedTpReturn.Should().Be(d.ExpectedTpReturn, name);
            e.HitGroups.Should().BeEquivalentTo(d.HitGroups, name);
        }
        // Example 4 without Sneak Attack, with CHR present but Climactic Flourish off: the spec figures stand.
        var r = Ok(Calc.Physical(Ex4Attacker with { Chr = 250 }, TargetA, Ws("Rudra's Storm"), 1500));
        Group(r, WsHitGroupKind.MainFirst, 1, 4001, 99, 0, 1.281875m, 7286.203971m);
        Rel(r.ExpectedDamage, 8359.551956m, "ExpectedDamage");
    }
}
