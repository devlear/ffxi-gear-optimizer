using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Engine;
using FFXIGearOptimizer.Engine.Buffs;
using EngineJob = FFXIGearOptimizer.Engine.Job;

namespace FFXIGearOptimizer.Core.Engine;

public sealed partial class EngineMapping
{
    public BuffMapping MapBuffs(BuffState? buffs, CharacterBuild build)
    {
        ArgumentNullException.ThrowIfNull(build);
        if (buffs is null) return new(BuffSelection.None, []);
        var warnings = new List<EngineWarning>();

        var songs = MapSongs(buffs, warnings);
        var rolls = MapRolls(buffs, warnings);
        var geomancy = MapGeomancy(buffs, warnings);
        var abilities = MapJobAbilities(buffs, build, warnings);
        var storm = MapStorm(buffs, build, warnings);
        string? food = null;
        if (!IsNone(buffs.FoodType))
        {
            if (Host.IsKnownFood(buffs.FoodType.Trim())) food = buffs.FoodType.Trim();
            else warnings.Add(new($"Food: {buffs.FoodType}", "is not a food the engine knows (BG Wiki page title); no food is applied."));
        }
        WarnUnsupported(buffs, warnings);

        var haste = buffs.Haste2 ? HasteSpell.HasteII : buffs.Haste ? HasteSpell.Haste : HasteSpell.None;
        var boost = BoostOf(buffs);

        bool empty = songs.Count == 0 && rolls.Count == 0 && geomancy.Count == 0 && abilities.Count == 0
                     && haste == HasteSpell.None && boost is null && storm is null && food is null;
        var selection = empty ? BuffSelection.None : new BuffSelection
        {
            Songs = songs, Rolls = rolls, Geomancy = geomancy, JobAbilities = abilities,
            Haste = haste, Boost = boost, Storm = storm, Food = food,
        };
        return new(selection, warnings);
    }

    public static Element? StormElement(BuffState? buffs) =>
        buffs is { } b && (b.Storm || b.Storm2) ? ToElement(b.StormElement) : null;

    public static Element? ToElement(string? name)
    {
        if (IsNone(name)) return null;
        if (Key(name).Equals("Thunder", StringComparison.OrdinalIgnoreCase)) return Element.Lightning;
        return TryEnum<Element>(name, out var e) ? e : null;
    }

    private List<SongBuff> MapSongs(BuffState b, List<EngineWarning> warnings)
    {
        var songs = new List<SongBuff>();
        foreach (var name in new[] { b.Song1, b.Song2, b.Song3, b.Song4, b.Song5 })
        {
            if (IsNone(name)) continue;
            if (ParseSong(name) is not { } id)
            {
                warnings.Add(new($"Song: {name}", "has no engine equivalent; it is not applied."));
                continue;
            }
            if (b.SongPlus > 0 && !Host.HasSongPlusMax(id))
                warnings.Add(new($"Song: {name}", "has no Song+ maximum in the engine data; Song+ is not applied to it."));
            int bonus = Math.Clamp(b.SongPlus, 0, Host.SongPlusMax(id));
            var enhancer = b.SoulVoice ? SongEnhancer.SoulVoice
                : b.Marcato && songs.Count == 0 ? SongEnhancer.Marcato
                : SongEnhancer.None;
            songs.Add(new SongBuff(id, SongBonus: bonus, Enhancer: enhancer));
        }
        return songs;
    }

    internal static SongId? ParseSong(string? name)
    {
        if (TryEnum<SongId>(name, out var id)) return id;
        string key = Key(name);
        if (key.StartsWith("Minuet", StringComparison.OrdinalIgnoreCase) && TryEnum("Valor" + key, out id)) return id;
        if (key.Equals("Madrigal", StringComparison.OrdinalIgnoreCase)) return SongId.BladeMadrigal;
        return null;
    }

    private static List<RollBuff> MapRolls(BuffState b, List<EngineWarning> warnings)
    {
        var rolls = new List<RollBuff>();
        foreach (var (name, number) in new[] { (b.Roll1, b.Roll1Value), (b.Roll2, b.Roll2Value) })
        {
            if (IsNone(name)) continue;
            if (ParseRoll(name) is not { } id)
            {
                warnings.Add(new($"Roll: {name}", "has no engine equivalent; it is not applied."));
                continue;
            }
            rolls.Add(new RollBuff(id, Math.Clamp(number, 1, 11),
                RollBonus: Math.Clamp(b.RollPlus, 0, 8),
                CrookedCards: b.CrookedCards && rolls.Count == 0));
        }
        return rolls;
    }

    internal static RollId? ParseRoll(string? name)
    {
        if (TryEnum<RollId>(name, out var id)) return id;
        string key = Key(name);
        if (!key.EndsWith("Roll", StringComparison.OrdinalIgnoreCase)) key += "Roll";
        if (TryEnum(key, out id)) return id;
        return TryEnum(key[..^4] + "sRoll", out id) ? id : null;
    }

    internal static readonly string[] GeomancyDebuffs = ["Frailty", "Torpor", "Malaise", "Languor"];

    private static List<GeoBuff> MapGeomancy(BuffState b, List<EngineWarning> warnings)
    {
        var geo = new List<GeoBuff>();
        int bonus = Math.Clamp(b.GeoPlus, 0, 10);
        foreach (var (name, source) in new[] { (b.Indi, GeoSource.Indi), (b.Geo, GeoSource.Geo), (b.Entrust, GeoSource.EntrustedIndi) })
        {
            if (IsNone(name)) continue;
            string spell = GeomancySpellName(name);
            if (GeomancyDebuffs.Contains(spell, StringComparer.OrdinalIgnoreCase)) continue;
            if (!TryEnum<GeoSpell>(spell, out var id))
            {
                warnings.Add(new($"{source}: {name}", "is not a player-side Geomancy effect the engine has; it is not applied."));
                continue;
            }
            var enhancer = source switch
            {
                GeoSource.EntrustedIndi => GeoEnhancer.None,
                _ when b.Bolster => GeoEnhancer.Bolster,
                GeoSource.Geo when b.BlazeOfGlory => GeoEnhancer.BlazeOfGlory,
                _ => GeoEnhancer.None,
            };
            geo.Add(new GeoBuff(id, source, GeomancyBonus: bonus, Enhancer: enhancer));
        }
        return geo;
    }

    internal static string GeomancySpellName(string name)
    {
        string n = name.Trim();
        foreach (var prefix in new[] { "Indi-", "Geo-" })
            if (n.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return n[prefix.Length..];
        return n;
    }

    private static StormBuff? MapStorm(BuffState b, CharacterBuild build, List<EngineWarning> warnings)
    {
        if (!b.Storm && !b.Storm2) return null;
        if (ToElement(b.StormElement) is not { } element)
        {
            warnings.Add(new(b.Storm2 ? "Storm II" : "Storm", "has no element chosen; no storm is applied."));
            return null;
        }
        if (build.MainJob != EngineJob.Sch)
            warnings.Add(new(b.Storm2 ? "Storm II" : "Storm",
                "adds its stat only with the caster's Stormsurge merits, assumed only for a Scholar player; weather effects still apply."));
        return new StormBuff(element, StormsurgeMerits: build.MainJob == EngineJob.Sch ? 5 : 0);
    }

    private static readonly (Func<BuffState, bool> IsOn, BaseStat Stat)[] Boosts =
    [
        (b => b.BoostStr, BaseStat.STR), (b => b.BoostDex, BaseStat.DEX), (b => b.BoostVit, BaseStat.VIT), (b => b.BoostAgi, BaseStat.AGI),
        (b => b.BoostInt, BaseStat.INT), (b => b.BoostMnd, BaseStat.MND), (b => b.BoostChr, BaseStat.CHR),
    ];

    private static StatBoost? BoostOf(BuffState b) => Boosts.Where(x => x.IsOn(b)).Select(x => new StatBoost(x.Stat)).FirstOrDefault();

    private static readonly HashSet<JobAbility> PartyAbilities = [JobAbility.Warcry, JobAbility.BloodRage];

    private static readonly (string Name, Func<BuffState, bool> IsOn, JobAbility Ability, EngineJob Job)[] Abilities =
    [
        ("Berserk", b => b.Berserk, JobAbility.Berserk, EngineJob.War),
        ("Warcry", b => b.Warcry, JobAbility.Warcry, EngineJob.War),
        ("Aggressor", b => b.Aggressor, JobAbility.Aggressor, EngineJob.War),
        ("Defender", b => b.Defender, JobAbility.Defender, EngineJob.War),
        ("Blood Rage", b => b.BloodRage, JobAbility.BloodRage, EngineJob.War),
        ("Mighty Strikes", b => b.MightyStrikes, JobAbility.MightyStrikes, EngineJob.War),
        ("Last Resort", b => b.LastResort, JobAbility.LastResort, EngineJob.Drk),
        ("Focus", b => b.Focus, JobAbility.Focus, EngineJob.Mnk),
        ("Dodge", b => b.Dodge, JobAbility.Dodge, EngineJob.Mnk),
        ("Footwork", b => b.Footwork, JobAbility.Footwork, EngineJob.Mnk),
        ("Impetus", b => b.Impetus, JobAbility.Impetus, EngineJob.Mnk),
        ("Hasso", b => b.Hasso, JobAbility.Hasso, EngineJob.Sam),
        ("Innin", b => b.Innin, JobAbility.Innin, EngineJob.Nin),
        ("Yonin", b => b.Yonin, JobAbility.Yonin, EngineJob.Nin),
        ("Composure", b => b.Composure, JobAbility.Composure, EngineJob.Rdm),
        ("Saber Dance", b => b.SaberDance, JobAbility.SaberDance, EngineJob.Dnc),
        ("Swordplay", b => b.Swordplay, JobAbility.Swordplay, EngineJob.Run),
        ("Velocity Shot", b => b.VelocityShot, JobAbility.VelocityShot, EngineJob.Rng),
        ("Sharpshot", b => b.Sharpshot, JobAbility.Sharpshot, EngineJob.Rng),
    ];

    private List<JobAbilityBuff> MapJobAbilities(BuffState b, CharacterBuild build, List<EngineWarning> warnings)
    {
        var list = new List<JobAbilityBuff>();
        foreach (var (name, isOn, ability, job) in Abilities)
        {
            if (!isOn(b)) continue;
            if (job == build.MainJob && Host.CanUseJobAbility(ability, 99, isMainJob: true))
                list.Add(new JobAbilityBuff(ability));
            else if (job == build.SubJob && Host.CanUseJobAbility(ability, build.SubJobLevel, isMainJob: false)
                     && ability is not (JobAbility.Innin or JobAbility.Yonin or JobAbility.Composure))
                list.Add(new JobAbilityBuff(ability, Level: build.SubJobLevel, JobPointLevels: 0, MeritLevels: 0));
            else if (PartyAbilities.Contains(ability))
                list.Add(new JobAbilityBuff(ability));
            else if (job == build.SubJob)
                warnings.Add(new(name, $"is not available to a /{job.Abbreviation()} at level {build.SubJobLevel} (main job only, or a higher level); it is not applied."));
            else
                warnings.Add(new(name, $"is a {job.Abbreviation()} ability and the player is not {job.Abbreviation()}; it is not applied."));
        }

        DropConflict(list, JobAbility.Berserk, JobAbility.Defender, "Berserk", "Defender", warnings);
        DropConflict(list, JobAbility.Warcry, JobAbility.BloodRage, "Warcry", "Blood Rage", warnings);
        return list;
    }

    private static void DropConflict(List<JobAbilityBuff> list, JobAbility keep, JobAbility drop, string keepName, string dropName,
        List<EngineWarning> warnings)
    {
        if (list.Any(a => a.Ability == keep) && list.RemoveAll(a => a.Ability == drop) > 0)
            warnings.Add(new(dropName, $"and {keepName} overwrite each other; only {keepName} is applied."));
    }

    internal static readonly (string Name, Func<BuffState, bool> IsOn)[] Unsupported =
    [
        ("Protect IV", b => b.ProtectIV), ("Protect V", b => b.ProtectV), ("Shell IV", b => b.ShellIV), ("Shell V", b => b.ShellV),
        ("Phalanx", b => b.Phalanx), ("Phalanx II", b => b.Phalanx2), ("Flurry", b => b.Flurry), ("Flurry II", b => b.Flurry2),
        ("Embrava", b => b.Embrava), ("Avatar's Favor", b => b.AvatarFavor), ("Mighty Guard", b => b.MightyGuard),
        ("Restraint", b => b.Restraint), ("Seigan", b => b.Seigan), ("Meditate", b => b.Meditate),
        ("Conspirator", b => b.Conspirator),
        ("Fan Dance", b => b.FanDance), ("Building Flourish", b => b.BuildingFlourish), ("Closed Position", b => b.ClosedPosition),
        ("Manafont", b => b.Manafont), ("Manawell", b => b.Manawell), ("Chainspell", b => b.Chainspell),
        ("Temper", b => b.Temper), ("Temper II", b => b.Temper2), ("Divine Emblem", b => b.DivineEmblem),
        ("Enlight II", b => b.Enlight2), ("Endark II", b => b.Endark2),
        ("Barrage", b => b.Barrage), ("Double Shot", b => b.DoubleShot), ("Triple Shot", b => b.TripleShot), ("Hover Shot", b => b.HoverShot),
        ("Sange", b => b.Sange), ("Enlightenment", b => b.Enlightenment), ("Theurgic Focus", b => b.TheurgicFocus),
        ("Rage", b => b.Rage), ("Frenzied Rage", b => b.FrenziedRage),
    ];

    private static void WarnUnsupported(BuffState b, List<EngineWarning> warnings)
    {
        foreach (var (name, isOn) in Unsupported)
            if (isOn(b)) warnings.Add(new(name, "is not computed by the engine; results do not include it."));
    }

    internal static readonly IReadOnlyDictionary<string, string> BuffPropertyCoverage = BuildCoverage();

    private static Dictionary<string, string> BuildCoverage()
    {
        var c = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var p in new[]
                 {
                     nameof(BuffState.Haste), nameof(BuffState.Haste2), nameof(BuffState.BoostStr),
                     nameof(BuffState.BoostDex), nameof(BuffState.BoostVit), nameof(BuffState.BoostAgi), nameof(BuffState.BoostInt),
                     nameof(BuffState.BoostMnd), nameof(BuffState.BoostChr),
                     nameof(BuffState.Storm), nameof(BuffState.Storm2), nameof(BuffState.StormElement),
                     nameof(BuffState.SongPlus), nameof(BuffState.Song1), nameof(BuffState.Song2), nameof(BuffState.Song3),
                     nameof(BuffState.Song4), nameof(BuffState.Song5), nameof(BuffState.SoulVoice), nameof(BuffState.Marcato),
                     nameof(BuffState.RollPlus), nameof(BuffState.Roll1), nameof(BuffState.Roll1Value), nameof(BuffState.Roll2),
                     nameof(BuffState.Roll2Value), nameof(BuffState.CrookedCards),
                     nameof(BuffState.GeoPlus), nameof(BuffState.Indi), nameof(BuffState.Geo), nameof(BuffState.Entrust),
                     nameof(BuffState.Bolster), nameof(BuffState.BlazeOfGlory), nameof(BuffState.FoodType),
                     nameof(BuffState.Berserk), nameof(BuffState.Warcry), nameof(BuffState.Aggressor), nameof(BuffState.Defender),
                     nameof(BuffState.BloodRage), nameof(BuffState.MightyStrikes), nameof(BuffState.LastResort),
                     nameof(BuffState.Focus), nameof(BuffState.Dodge), nameof(BuffState.Footwork), nameof(BuffState.Impetus),
                     nameof(BuffState.Hasso), nameof(BuffState.Innin), nameof(BuffState.Yonin), nameof(BuffState.Composure),
                     nameof(BuffState.SaberDance), nameof(BuffState.Swordplay), nameof(BuffState.VelocityShot),
                     nameof(BuffState.Sharpshot),
                 })
            c[p] = "mapped";
        foreach (var p in new[]
                 {
                     nameof(BuffState.Klimaform), nameof(BuffState.Ebullience), nameof(BuffState.Futae),
                     nameof(BuffState.SneakAttack), nameof(BuffState.TrickAttack), nameof(BuffState.ClimacticFlourish),
                 })
            c[p] = "condition";
        foreach (var p in new[] { nameof(BuffState.Celerity), nameof(BuffState.Alacrity), nameof(BuffState.LightArts), nameof(BuffState.DarkArts) })
            c[p] = "app";
        foreach (var p in new[]
                 {
                     nameof(BuffState.EnhancingMagicSkill), nameof(BuffState.SummoningSkill), nameof(BuffState.AvatarFavorPlus),
                     nameof(BuffState.GeoPotency),
                 })
            c[p] = "unused";
        foreach (var p in new[]
                 {
                     nameof(BuffState.ProtectIV), nameof(BuffState.ProtectV), nameof(BuffState.ShellIV), nameof(BuffState.ShellV),
                     nameof(BuffState.Phalanx), nameof(BuffState.Phalanx2), nameof(BuffState.Flurry), nameof(BuffState.Flurry2),
                     nameof(BuffState.Embrava), nameof(BuffState.AvatarFavor), nameof(BuffState.MightyGuard),
                     nameof(BuffState.Restraint), nameof(BuffState.Seigan), nameof(BuffState.Meditate),
                     nameof(BuffState.Conspirator),
                     nameof(BuffState.FanDance), nameof(BuffState.BuildingFlourish), nameof(BuffState.ClosedPosition),
                     nameof(BuffState.Manafont), nameof(BuffState.Manawell), nameof(BuffState.Chainspell),
                     nameof(BuffState.Temper), nameof(BuffState.Temper2), nameof(BuffState.DivineEmblem),
                     nameof(BuffState.Enlight2), nameof(BuffState.Endark2), nameof(BuffState.Barrage), nameof(BuffState.DoubleShot),
                     nameof(BuffState.TripleShot), nameof(BuffState.HoverShot), nameof(BuffState.Sange),
                     nameof(BuffState.Enlightenment), nameof(BuffState.TheurgicFocus), nameof(BuffState.Rage),
                     nameof(BuffState.FrenziedRage),
                 })
            c[p] = "warned";
        return c;
    }
}
