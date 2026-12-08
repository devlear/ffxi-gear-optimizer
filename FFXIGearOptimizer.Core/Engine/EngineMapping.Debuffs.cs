using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Engine.Enemies;

namespace FFXIGearOptimizer.Core.Engine;

public sealed partial class EngineMapping
{
    /// <summary>The Dia tiers the engine applies, as the debuff dialog lists them ("Dia II"); each maps back through <see cref="MapDebuffs"/>.</summary>
    public static IReadOnlyList<string> DiaOptions { get; } = OptionNames<DiaTier>();

    /// <summary>The engine's Defense Down effects (spec 03), as the debuff dialog lists them ("Armor Break").</summary>
    public static IReadOnlyList<string> DefenseDownOptions { get; } = OptionNames<DefenseDownEffect>();

    /// <summary>The engine's Evasion Down effects (spec 03), as the debuff dialog lists them ("Distract III").</summary>
    public static IReadOnlyList<string> EvasionDownOptions { get; } = OptionNames<EvasionDownEffect>();

    // Every member but None and Custom (Custom needs a value the app does not ask for), split into words: "DistractIII" →
    // "Distract III". TryEnum reads the words back by their letters, so each name maps to its member.
    private static string[] OptionNames<T>() where T : struct, Enum =>
        Enum.GetNames<T>().Where(n => n is not ("None" or "Custom")).Select(Words).ToArray();

    private static string Words(string member)
    {
        var sb = new System.Text.StringBuilder(member.Length + 4);
        for (int i = 0; i < member.Length; i++)
        {
            if (i > 0 && char.IsUpper(member[i]) && !char.IsUpper(member[i - 1])) sb.Append(' ');
            sb.Append(member[i]);
        }
        return sb.ToString();
    }

    /// <summary>
    /// The target's debuffs (<see cref="DebuffState"/>) plus the Geomancy debuffs the party casts (<see cref="BuffState"/>
    /// Indi-/Geo-/Entrust Frailty, Torpor, Malaise, Languor) as a <see cref="DebuffSelection"/>. Picks the engine has no value for
    /// become warnings. The result always passes <c>EnemyCalculator.Apply</c>'s validation.
    /// </summary>
    public static DebuffMapping MapDebuffs(DebuffState? debuffs, BuffState? buffs = null)
    {
        var warnings = new List<EngineWarning>();
        var dia = DiaTier.None;
        bool lightShot = false;
        int sluggish = 0;
        var defenseDown = DefenseDownEffect.None;
        var evasionDown = EvasionDownEffect.None;
        var magicDefenseDown = MagicDefenseDownEffect.None;

        if (debuffs is not null)
        {
            if (!IsNone(debuffs.DiaLevel))
            {
                if (TryEnum(debuffs.DiaLevel, out DiaTier tier)) dia = tier;
                else warnings.Add(new($"Dia: {debuffs.DiaLevel}", "is not a Dia tier the engine has (Dia, Dia II, Dia III); no Dia is applied."));
            }

            lightShot = debuffs.LightShot;
            if (lightShot && dia == DiaTier.None)
                warnings.Add(new("Light Shot", "only strengthens Dia's defense down; with no Dia it has no effect."));

            sluggish = Math.Clamp(debuffs.BoxStepLevel, 0, 10);

            if (!IsNone(debuffs.DefenseDownEffect))
            {
                string key = Key(debuffs.DefenseDownEffect);
                if (key.StartsWith("BoxStep", StringComparison.OrdinalIgnoreCase))
                    // Older lists offered Box Step here: at full level (Sluggish Daze 10), or 5 from a Dancer sub job.
                    sluggish = Math.Max(sluggish, key.Contains("sub", StringComparison.OrdinalIgnoreCase) ? 5 : 10);
                else if (key.Equals("Ageha", StringComparison.OrdinalIgnoreCase)) defenseDown = DefenseDownEffect.TachiAgeha;
                else if (TryEnum(debuffs.DefenseDownEffect, out DefenseDownEffect dd)) defenseDown = dd;
                else warnings.Add(new($"Defense Down: {debuffs.DefenseDownEffect}", "has no engine equivalent; it is not applied."));
            }

            if (!IsNone(debuffs.EvasionDownEffect))
            {
                if (TryEnum(debuffs.EvasionDownEffect, out EvasionDownEffect ed)) evasionDown = ed;
                else warnings.Add(new($"Evasion Down: {debuffs.EvasionDownEffect}", "has no engine equivalent; it is not applied."));
            }

            // The engine keeps one slot per family and does not fill the others itself (spec 03 A14); the app's single pick
            // means the effect is on the target, so it lands in every family it belongs to.
            if (defenseDown == DefenseDownEffect.SwoopingFrenzy) magicDefenseDown = MagicDefenseDownEffect.SwoopingFrenzy;
            if (defenseDown == DefenseDownEffect.FullBreak && evasionDown == EvasionDownEffect.None) evasionDown = EvasionDownEffect.FullBreak;
        }

        GeomancyDebuff? frailty = null, torpor = null, malaise = null, languor = null;
        if (buffs is not null)
        {
            GeomancyPlusItem? item = null; // read only when a Geomancy debuff is picked, so its warning shows only then
            // A luopan first (it can take Blaze of Glory), then the caster's own Indi, then an entrusted Indi.
            foreach (var (name, source, entrusted) in new[]
                     {
                         (buffs.Geo, GeomancySource.Geocolure, false),
                         (buffs.Indi, GeomancySource.Indicolure, false),
                         (buffs.Entrust, GeomancySource.Indicolure, true),
                     })
            {
                if (IsNone(name)) continue;
                string spell = GeomancySpellName(name);
                if (!GeomancyDebuffs.Contains(spell, StringComparer.OrdinalIgnoreCase)) continue;
                item ??= GeomancyItem(buffs.GeoPlus, warnings);
                var enhancement = entrusted ? GeomancyEnhancement.Entrust
                    : buffs.Bolster ? GeomancyEnhancement.Bolster
                    : buffs.BlazeOfGlory && source == GeomancySource.Geocolure ? GeomancyEnhancement.BlazeOfGlory
                    : GeomancyEnhancement.None;
                var debuff = new GeomancyDebuff(source, Item: item.Value, Enhancement: enhancement);
                switch (spell.ToLowerInvariant())
                {
                    case "frailty": frailty ??= debuff; break;
                    case "torpor": torpor ??= debuff; break;
                    case "malaise": malaise ??= debuff; break;
                    case "languor": languor ??= debuff; break;
                }
            }
        }

        var selection = dia == DiaTier.None && !lightShot && sluggish == 0 && defenseDown == DefenseDownEffect.None
                        && evasionDown == EvasionDownEffect.None && magicDefenseDown == MagicDefenseDownEffect.None
                        && frailty is null && torpor is null && malaise is null && languor is null
            ? DebuffSelection.None
            : new DebuffSelection
            {
                Dia = dia, LightShot = lightShot, SluggishDazeLevel = sluggish, DefenseDown = defenseDown,
                EvasionDown = evasionDown, MagicDefenseDown = magicDefenseDown,
                Frailty = frailty, Torpor = torpor, Malaise = malaise, Languor = languor,
            };
        return new(selection, warnings);
    }

    /// <summary>
    /// The party panel's "Geo Plus" (the caster's Geomancy+ total) as the engine's Geomancy+ item: Eminent Bell +3, Dunna +5,
    /// Bagua Charm +1 +6, Bagua Charm +2 +7, Idris +10. Another total uses the next lower item, with a warning.
    /// </summary>
    internal static GeomancyPlusItem GeomancyItem(int geoPlus, List<EngineWarning> warnings)
    {
        (int Plus, GeomancyPlusItem Item)[] items =
        [
            (10, GeomancyPlusItem.Idris), (7, GeomancyPlusItem.BaguaCharmPlus2), (6, GeomancyPlusItem.BaguaCharmPlus1),
            (5, GeomancyPlusItem.Dunna), (3, GeomancyPlusItem.EminentBell), (0, GeomancyPlusItem.None),
        ];
        int plus = Math.Clamp(geoPlus, 0, 10);
        var (used, item) = items.First(i => i.Plus <= plus);
        if (used != geoPlus)
            warnings.Add(new($"Geo Plus {geoPlus}", $"matches no single Geomancy+ item; the target's debuffs use +{used} ({item})."));
        return item;
    }
}
