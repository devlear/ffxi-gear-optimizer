namespace FFXIGearOptimizer.Engine.Enemies;

/// <summary>Dia tier on the target (spec 03, 3.1.1). One at a time; higher tiers overwrite lower.</summary>
public enum DiaTier { None, Dia, DiaII, DiaIII }

/// <summary>The one active Defense Down effect (spec 03, 3.1.5).</summary>
public enum DefenseDownEffect
{
    None, ArmorBreak, FullBreak, ShellCrusher, TachiAgeha, MetatronTorment, GarlandOfBliss, Angon, SpiritSurgeJump,
    AcidBolt, GashingBolt, AbrasionBolt, Tourbillion, Bilgestorm, TenebralCrush, SweepingGouge, BenthicTyphoon,
    Enervation, FrightfulRoar, Seedspray, CorrosiveOoze, Gungnir, NitricBaselard, OxidantBaselard, SwoopingFrenzy,
    Rhinowrecker, SweepingGougeRaaz, TortoiseStomp, CorrosiveOozeSlug, ArmorShatterer, Custom,
}

/// <summary>The one active Evasion Down effect (spec 03, 3.2.1).</summary>
public enum EvasionDownEffect
{
    None, Distract, DistractII, DistractIII, Feint, ShieldBreak, FullBreak, Randgrith, PyrrhicKleos, Infrasonics,
    InfrasonicsLizard, HiFreqFieldBeetle, Knockout, DiamondStorm, Custom,
}

/// <summary>Frazzle tier on the target (spec 03, 3.3.1).</summary>
public enum FrazzleTier { None, Frazzle, FrazzleII, FrazzleIII }

/// <summary>The one active Magic Defense Down effect (spec 03, 3.4.1).</summary>
public enum MagicDefenseDownEffect
{
    None, TearingGust, BenthicTyphoon, AcridStream, Enervation, Shattersoul, Vidohunir, SwoopingFrenzy, PestilentPlume, Custom,
}

/// <summary>Geomancy+ item used for the cast (spec 03, 3.5). Dunna, Nepote Bell and Bagua Charm share one value.</summary>
public enum GeomancyPlusItem { None, EminentBell, Dunna, NepoteBell, BaguaCharm, BaguaCharmPlus1, BaguaCharmPlus2, Idris }

/// <summary>At most one enhancement on a geomancy effect (spec 03, 3.5).</summary>
public enum GeomancyEnhancement { None, Bolster, BlazeOfGlory, Entrust }

/// <summary>Indi- (aura on a player) or Geo- (luopan) cast.</summary>
public enum GeomancySource { Indicolure, Geocolure }

/// <summary>
/// A geomancy debuff (Frailty, Torpor, Languor or Malaise). <paramref name="BasePotency"/> null means the 900-skill value;
/// for Frailty it is a percentage (e.g. 14.8), for the others whole points.
/// </summary>
public sealed record GeomancyDebuff(
    GeomancySource Source,
    decimal? BasePotency = null,
    GeomancyPlusItem Item = GeomancyPlusItem.None,
    GeomancyEnhancement Enhancement = GeomancyEnhancement.None);
