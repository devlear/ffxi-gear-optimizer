using System.Globalization;
using System.Text.RegularExpressions;

namespace FFXIGearOptimizer.Core.Gear.Import;

/// <summary>
/// Stats read from one item description. <see cref="Unquantified"/> lists stats the description
/// mentions without a number (for example <c>Enhances "Resist Silence" effect</c>).
/// </summary>
/// <remarks>
/// <see cref="Stats"/> are base stats: the main text plus the top Unity Ranking value of each stat (the
/// Unity rank is assumed to be the best). <see cref="Unity"/> repeats those Unity values on their own.
/// <see cref="Weather"/> holds the stats an elemental weather line adds (element to stat to value), which
/// count only under the player's matching storm, never as base stats. <see cref="Cleared"/> lists stats
/// that only a weather (or other weather-conditional) line mentions, so the item has no base value for them.
/// </remarks>
public sealed record ParsedItemStats(IReadOnlyDictionary<string, double> Stats, IReadOnlyList<string> Unquantified)
{
    public IReadOnlyDictionary<string, double> Unity { get; init; } = new Dictionary<string, double>();

    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>> Weather { get; init; } =
        new Dictionary<string, IReadOnlyDictionary<string, double>>();

    public IReadOnlyList<string> Cleared { get; init; } = [];

    /// <summary>
    /// Stats that count only while a job ability is in use ("Grimoire: Magic Accuracy+31", "Jump: "Double Attack"+7%"),
    /// by ability ("Grimoire", "Arts", "Jump", "High Jump", "All Jumps", "Parry", "Climactic Flourish", ...) then gear key.
    /// Never base stats. Casting time is stored as "Spellcasting Time%" under "Arts" or "Grimoire".
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>> Ability { get; init; } =
        new Dictionary<string, IReadOnlyDictionary<string, double>>();

    /// <summary>
    /// Stats that count only in one slot ("Right ear: "Double Attack"+7%"), by gear slot key then gear key:
    /// "ear1" (left ear), "ear2" (right ear) or "main" (main hand). Never base stats.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>> Slot { get; init; } =
        new Dictionary<string, IReadOnlyDictionary<string, double>>();

    /// <summary>
    /// Flat stats the old import misread from a percent ("HP+10%" stored as HP 10): key to the misread value. The
    /// enricher removes that value (or, when the main text also has a flat value, <see cref="Stats"/> holds it).
    /// </summary>
    public IReadOnlyDictionary<string, double> Misread { get; init; } = new Dictionary<string, double>();

    /// <summary>
    /// Main-text stats the imports read but used to drop ("Magic Atk. Bonus", which they looked for as "Magic Att. Bonus",
    /// and Magic Damage, which they never read). The enricher adds each one only where the item has no value for it, so
    /// hand-entered (augmented) values stay as they are.
    /// </summary>
    public IReadOnlyDictionary<string, double> FillIfMissing { get; init; } = new Dictionary<string, double>();
}

/// <summary>
/// Turns an FFXI client item description into the healing, casting, defensive and resist stat keys
/// used by the gear builder. Pure function. Conditional blocks (Set bonuses, day effects, latent effects,
/// pet effects) are ignored. Unity Ranking lines count their top value as a base stat; elemental weather
/// lines ("Rainy weather: Accuracy+30") are returned in <see cref="ParsedItemStats.Weather"/>.
/// </summary>
public static class ItemDescriptionParser
{
    private const RegexOptions Options = RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase;

    private const string Signed = @"\s*([+-]\d+)";

    private const string ConditionalMarkers =
        @"Set(?:\s*\([^)\r\n]*\))?:|On\s+(?:\w+days?|\w+\s+weather|\w+\s+day)\b|Unity Ranking:|Latent effect:|Pet:|Avatar:|Automaton:|Wyvern:|Luopan:";

    // Each prefix starts a conditional block that runs to the end of the description.
    private static readonly Regex ConditionalStart = new(
        @"(?:^|\s)(?:" + ConditionalMarkers + "|" + ContentMarkers + "|" + IgnoredMarkers + ")",
        Options);

    // Area- and content-only blocks ("Domain Invasion: Fast Cast+50%") are never the player's stats. Each runs to the end
    // of the description, so the main text is cut there, and a stat only such a block names is cleared from the item.
    private const string ContentMarkers = "Domain Invasion:|Besieged:|Campaign:|Legion:|Assault:|Salvage:|Reives:|In Dynamis:|Sortie:";

    // Day and time words, alone or joined ("Full Moon + Darksday + Nighttime:", "Lightsday + Daytime:", "Watersday:").
    private const string TimeWord =
        @"(?:Full Moon|New Moon|Daytime|Nighttime|(?:Fire|Ice|Wind|Earth|Lightning|Light|Water|Dark)s?days?)";

    // Sections that are never the player's stats (the user's ruling): nation, time, status-ailment, stance, song, monster
    // family, Trust, enchantment, Aftermath and experience lines. Like the content blocks, each runs to the end of the
    // description (none of them is followed by base stats in the exports), and a stat only such a block names is cleared.
    private const string IgnoredMarkers =
        @"Dynamis\s*\(D\):|Garrison:|Sphere:|Citizens?\s+of\s+(?:Bastok|San d'Oria|Windurst):|In\s+(?:San d'Oria|Bastok|Windurst):" +
        @"|In areas[^:\r\n]*control:|While in Adoulin:|East(?:ern|\.)\s*Ulbuka:|Dusk to dawn:|Evening to early morning:" +
        @"|Depending on day:|" + TimeWord + @"(?:\s*\+\s*" + TimeWord + @")*:" +
        @"|Paralysis:|Poison:|Silenced?:|Bind:|Charmed:|Curse:|Blind:|While blinded:|While asleep:|While sleeping:|Sleep:" +
        @"|Petrification:|Amnesia:|Zanshin:|Seigan:|Innin:|""?Defender""?:|Counter:|Afflatus Misery:|Minuet:|Minne:" +
        @"|Song effects:|Songs:|Skillchain:|Weapon skill hit:|Physical damage taken:|Physical damage:|Sword enhancement spells:" +
        @"|Vs\.\s[^:\r\n]+:|Additional effect(?:\s+vs\.\s[^:\r\n]+)?:|Fellow:|Trust:|Enchantment(?:\s*\([^)\r\n]*\))?:|Dispense:" +
        @"|Aftermath(?:\s*\([^)\r\n]*\))?:|Magnus stone equipped:|Virtue stone equipped:|Costume:|Experience point bonus:" +
        @"|Capacity point bonus:|Maximum duration:|Maximum bonus:|Fishing support:|Fishing skill[^:\r\n]*:|Hot and Cold Game:" +
        @"|Personal chocobo:|Monster Rearing:|Barehanded:|Unarmed:|Hallmark Bonus:|Gallantry Bonus:|Mastery Rank:|Scavenge:";

    // Never-the-player's-stats lines that sit before base stats ("\"Third Eye\": ...\nMagic Damage taken-7%"): only the
    // line (and its wrapped continuation) is cut out, as weather lines are. Job-ability states, songs and conditions.
    private const string IgnoredLineLabels =
        @"""(?:Hasso|Yonin|Third Eye|Sekkanoki|Cover|Steps|Triple Shot|Berserk|Souleater|Utsusemi|Madrigal|Auto-Attack)"":" +
        @"|(?:Sekkanoki|Cover|Double Shot|Samba|Boost|Puppetmaster|Weapon skill|Sandstorms|Lightning damage|Melee attack" +
        @"|Pet Alive|When in front of enemy):|""Phantom Roll"" effect:|During ""Waltz"":";

    // Job-ability sections whose stats are stored apart (ParsedItemStats.Ability). "Arts casting time" has no colon.
    private const string AbilityLabels =
        @"(?<ability>""?(?:(?:High|Spirit|Soul|Super)\s)?Jump""?|All Jumps|Parry|Climactic Flourish|Striking Flourish|Grimoire|Arts)" +
        @"(?::|(?=\s+(?:spell)?casting time))";

    // Slot-only sections (ParsedItemStats.Slot).
    private const string SlotLabels = @"(?<slot>Right ear|Left ear|Main hand):";

    private static readonly Regex ContentStart = new(@"(?:^|\s)(?:" + ContentMarkers + "|" + IgnoredMarkers + ")", Options);

    private static readonly Regex LabeledLine = new(
        @"(?<=^|\s)(?:(?<ignored>" + IgnoredLineLabels + ")|" + AbilityLabels + "|" + SlotLabels + ")", Options);

    // Any section label: where a block-scoped section ends.
    private const string AnyLabelPattern =
        @"(?<=^|\s)(?:" + ConditionalMarkers + "|" + ContentMarkers + "|" + IgnoredMarkers + "|" + IgnoredLineLabels + "|" +
        AbilityLabels + "|" + SlotLabels + ")";

    private static readonly Regex AnyLabel = new(AnyLabelPattern, Options);

    // Sections whose stats run over several lines up to the next label: slots, the flourishes, and an unquoted "Jump:"
    // (Rhomphaia: Jump: "Double Attack"+7% / "TP Bonus"+50). The others are one line plus its wrapped continuation.
    private static readonly HashSet<string> BlockAbilities = new(StringComparer.OrdinalIgnoreCase)
    {
        "Climactic Flourish", "Striking Flourish", "Jump",
    };

    private static readonly (string Key, Regex Pattern)[] Quantified =
    [
        ("Cure Potency II", Rx("\"Cure\" potency\\s*II" + Signed)),
        // e.g. Vocane Ring +1: Potency of "Cure" effect received +6%
        ("Cure Potency Received", Rx("Potency of \"Cure\" effects? received" + Signed)),
        ("Cure Potency", Rx("\"Cure\" potency" + Signed)),
        ("Cure MP Conversion", Rx("Converts (\\d+)% of \"Cure\" amount to MP")),
        ("Healing Magic Skill", Rx("Healing magic skill" + Signed)),
        ("Divine Benison", Rx("\"Divine Benison\"" + Signed)),
        ("Fast Cast", Rx("\"Fast Cast\"" + Signed)),
        ("Conserve MP", Rx("\"Conserve MP\"" + Signed)),
        ("Enmity", Rx(@"(?<![A-Za-z])Enmity" + Signed)),
        ("Refresh", Rx("\"Refresh\"" + Signed)),
        ("Regen Potency", Rx("\"Regen\" potency" + Signed)),
        ("Regen Duration", Rx("\"Regen\" effect duration" + Signed)),
        ("Regen", Rx("\"Regen\"" + Signed)),
        // "Spell interruption rate down 10%", and Staunch Tathlum's "Spell interruption rate -11%".
        ("SIRD", Rx(@"Spell interruption rate\s*(?:down\s*|-\s*)(\d+)")),
        ("Enhancing Magic Duration", Rx(@"Enhancing magic duration" + Signed)),
        ("Resist All Status", Rx(@"Resistance to all status ailments" + Signed)),
        ("Magic Evasion", Rx(@"Magic Evasion" + Signed)),
        ("Evasion", Rx(@"(?<!Magic )Evasion" + Signed)),
        ("PDT", Rx(@"(?<!Absorbs )Physical Damage taken" + Signed + "%")),
        ("MDT", Rx(@"(?<!Absorbs )Magic Damage taken" + Signed + "%")),
        ("BDT", Rx(@"Breath Damage taken" + Signed + "%")),
        // "Synergy Damage taken" (crafting smocks) is not combat damage taken.
        ("DT", Rx(@"(?<!Physical )(?<!Magic )(?<!Breath )(?<!Absorbs )(?<!Synergy )Damage taken" + Signed + "%")),
        // Percent max HP/MP ("HP+10%"); flat "HP+30" is the import's HP key.
        ("HP%", Rx(@"(?<![A-Za-z])HP" + Signed + @"\s*%")),
        ("MP%", Rx(@"(?<![A-Za-z])MP" + Signed + @"\s*%")),
    ];

    // Main-text stats the imports dropped (see ParsedItemStats.FillIfMissing). A value right after "Reives:" or
    // "Right ear:"/"Left ear:" is conditional, so it is skipped; "Magic Damage taken" has no sign after "Damage".
    private static readonly (string Key, Regex Pattern)[] FillIfMissingStats =
    [
        ("Magic Attack", Rx(@"(?<![A-Za-z:]\s)""Magic Atk\. Bonus""" + Signed)),
        ("Magic Damage", Rx(@"(?<![A-Za-z:]\s)(?<![A-Za-z])Magic Damage" + Signed + @"(?!\d|\s*%)")),
    ];

    // The import's flat HP/MP reading (MissingGearImporter / import-xml-gear.ps1 before the percent fix): the first
    // "HP+N" anywhere in the description, which a percent ("HP+10%") fooled. Group 2 is the "%" when it did.
    private static readonly (string Key, Regex ImportRead, Regex Flat)[] PercentMisreads =
    [
        ("HP", Rx(@"HP([+-]\d+)(%?)"), Rx(@"(?<![A-Za-z])HP\s*([+-]\d+)(?!\d|\s*%)")),
        ("MP", Rx(@"MP([+-]\d+)(%?)"), Rx(@"(?<![A-Za-z])MP\s*([+-]\d+)(?!\d|\s*%)")),
    ];

    // ---- Casting speed ----
    // Reductions are negative, as the description writes them ("-12%"). A value with a "%" gets a "%" key
    // ("Song Spellcasting Time%"), one without is seconds ("Song Recast (s)"). Quick Cast is a positive chance.

    // Conditional prefixes the shared cut above does not know: these lines are not base stats.
    private static readonly Regex CastingConditionalStart = ContentStart;

    private const string CastingTypes =
        "(?<type>Cure|Utsusemi|Stoneskin|Song|(?:Healing|Enhancing|Enfeebling|Elemental|Dark|Divine|Blue|Summoning|Black) magic)";

    // "Song spellcasting time -9%", "\"Cure\" casting time -7%", "Elemental magic casting time -5%".
    private static readonly Regex SpellcastingTime = Rx(
        @"(?<![A-Za-z])""?" + CastingTypes + @"""?:?\s+(?:spell)?casting time\s*-\s*(?<n>\d+)(?<pct>\s*%)?");

    // An Arts or Grimoire section's casting time ("Arts: casting time -13%", "Grimoire: Spellcasting time -12%"), read from
    // the section's text after the label; and the same without an amount ("Grimoire: Reduces spellcasting time").
    private static readonly Regex AbilitySpellcastingTime = Rx(@"^\s*(?:spell)?casting time\s*-\s*(?<n>\d+)(?<pct>\s*%)?");
    private static readonly Regex AbilitySpellcastingUnquantified = Rx(@"^\s*Reduces spellcasting time");

    // A plain "Spellcasting time -N%" with no type or prefix.
    private static readonly Regex GenericSpellcastingTime = Rx(@"(?<![A-Za-z:""]\s)(?<![A-Za-z""])Spellcasting time\s*-\s*(?<n>\d+)(?<pct>\s*%)?");

    // "Song recast delay -2" (seconds), "Elemental magic recast delay -13%". Job-ability recasts ("Reward", "Blood Pact", ...) are not types here.
    private static readonly Regex SpellRecast = Rx(
        @"(?<![A-Za-z])""?(?<type>Song|Ninjutsu|Elemental magic|Blue magic|Healing magic)""?\s+recast (?:delay|time)\s*-\s*(?<n>\d+)(?<pct>\s*%)?");

    private static readonly Regex QuickCast = Rx(@"Occ\. quickens spellcasting\s*\+\s*(\d+)\s*%");

    // Casting-speed lines with no number; the same key is the stat once an amount is known.
    private static readonly (string Key, Regex Pattern)[] UnquantifiedCasting =
    [
        ("Spellcasting Time%", Rx(@"(?<![A-Za-z:""]\s)(?<![A-Za-z""])Reduces spellcasting time")),
        ("Elemental Magic Recast%", Rx(@"(?:Decreases|Reduces|Shortens) elemental magic recast (?:delay|time)(?!\s*-)")),
        ("Spirit Recast%", Rx(@"Shortens magic recast time for spirits")),
        ("Elemental Avatar Recast%", Rx(@"Shortens magic recast time for elemental avatars")),
    ];

    // Effects stated without a number. "Adds ... effect" counts as +1 (an explicit "Refresh"+N wins);
    // "Enhances ... effect" is recorded as unquantified.
    private static readonly (string Key, Regex Pattern)[] AddsEffect =
    [
        ("Refresh", Rx("Adds \"Refresh\" effect")),
        ("Regen", Rx("Adds \"Regen\" effect")),
    ];

    private static readonly (string Key, Regex Pattern)[] EnhancesEffect =
    [
        ("Fast Cast", Rx("Enhances \"Fast Cast\" effect")),
        ("Cure Potency II", Rx("Enhances \"Cure\" potency\\s*II effect")),
    ];

    private static readonly string[] Ailments =
    [
        "Silence", "Paralyze", "Sleep", "Petrify", "Stun", "Charm", "Amnesia", "Slow",
        "Bind", "Gravity", "Poison", "Blind", "Virus", "Curse", "Death",
    ];

    private static readonly Regex StatusResist = Rx("\"Resist (" + string.Join('|', Ailments) + ")\"" + Signed);
    private static readonly Regex StatusResistUnquantified = Rx("Enhances \"Resist (" + string.Join('|', Ailments) + ")\" effect");
    private static readonly Regex RegenPotencyUnquantified = Rx("Enhances potency of \"Regen\"");  // Cleric's Bliaut: no trailing "effects"
    private static readonly Regex ElementResist = Rx("≺Element:\\s*(Fire|Ice|Air|Wind|Earth|Thunder|Lightning|Water|Light|Dark)≻" + Signed);

    public static ParsedItemStats Parse(string? description)
    {
        var stats = new Dictionary<string, double>();
        var unquantified = new List<string>();

        if (string.IsNullOrWhiteSpace(description) || description.Trim() == ".")
            return new ParsedItemStats(stats, unquantified);

        // Weather lines can sit before real stats (Poroggo Coat +1), so they are cut out, not cut off.
        var (withoutWeather, weatherLines) = ExtractWeatherLines(description);
        // Ability, slot and ignored-line sections can sit before base stats too, so they are cut out the same way.
        var (remaining, sections) = ExtractLabeledSections(withoutWeather);
        var unityText = UnitySegment(remaining);
        var content = ContentStart.Match(remaining);
        var contentText = content.Success ? remaining[content.Index..] : "";
        foreach (var section in sections.Where(s => s.Kind == SectionKind.Ignored))
            contentText += " " + section.Text;

        var text = remaining;
        var cut = ConditionalStart.Match(text);
        if (cut.Success)
            text = text[..cut.Index];
        text = Normalize(text);

        foreach (var (key, pattern) in Quantified)
        {
            var match = pattern.Match(text);
            if (match.Success)
                stats[key] = Number(match);
        }

        foreach (var (key, value) in ReadCasting(text))
            stats[key] = value;

        foreach (var (key, pattern) in AddsEffect)
        {
            if (pattern.IsMatch(text))
                stats.TryAdd(key, 1);
        }

        foreach (var (key, pattern) in EnhancesEffect)
        {
            if (!stats.ContainsKey(key) && pattern.IsMatch(text))
                AddUnquantified(unquantified, key);
        }

        var castText = CastingText(text);
        foreach (var (key, pattern) in UnquantifiedCasting)
        {
            if (!stats.ContainsKey(key) && pattern.IsMatch(castText))
                AddUnquantified(unquantified, key);
        }

        foreach (Match match in StatusResist.Matches(text))
            stats.TryAdd($"Resist {Capitalize(match.Groups[1].Value)}", Number(match, 2));

        foreach (Match match in ElementResist.Matches(text))
            stats.TryAdd($"{ElementName(match.Groups[1].Value)} Resist", Number(match, 2));

        foreach (Match match in StatusResistUnquantified.Matches(text))
            AddUnquantified(unquantified, $"Resist {Capitalize(match.Groups[1].Value)}");

        if (RegenPotencyUnquantified.IsMatch(text))
            AddUnquantified(unquantified, "Regen Potency");

        // The import stored "HP+10%" as flat HP 10: report the misread value, and the true flat value if the main text has one.
        var misread = new Dictionary<string, double>();
        var whole = Normalize(description);
        foreach (var (key, importRead, flat) in PercentMisreads)
        {
            var first = importRead.Match(whole);
            if (!first.Success || first.Groups[2].Value != "%") continue;
            misread[key] = Number(first);
            var real = flat.Match(text);
            if (real.Success) stats[key] = Number(real);
        }

        var fill = new Dictionary<string, double>();
        foreach (var (key, pattern) in FillIfMissingStats)
        {
            var match = pattern.Match(text);
            if (match.Success)
                fill[key] = Number(match);
        }

        foreach (var section in sections.Where(s => s.Kind == SectionKind.Ability && AbilitySpellcastingUnquantified.IsMatch(s.Text)))
            AddUnquantified(unquantified, $"{section.Name} Spellcasting Time%");

        return ApplyConditionals(stats, unquantified, text, unityText, weatherLines, contentText, sections)
            with { Misread = misread, FillIfMissing = fill };
    }

    private enum SectionKind { Ignored, Ability, Slot }

    /// <summary>A labeled section cut out of the main text: its kind, its name (ability, or slot key) and its text after the label.</summary>
    private sealed record Section(SectionKind Kind, string Name, string Text);

    /// <summary>
    /// The description without its ability, slot and ignored-line sections, and those sections. A slot section, a flourish
    /// and an unquoted "Jump:" run to the next section label; the others are their line, the next line when nothing follows
    /// the label, and any wrapped continuation (a line starting in lower case). Labels inside a block that runs to the end of
    /// the description (Set:, Pet:, Domain Invasion:, Dynamis (D):, ...) belong to that block and are left alone.
    /// </summary>
    private static (string Remaining, List<Section> Sections) ExtractLabeledSections(string text)
    {
        var sections = new List<Section>();
        var cutOff = ConditionalStart.Match(text);
        var limit = cutOff.Success ? cutOff.Index : text.Length;
        var rest = new System.Text.StringBuilder();
        var position = 0;

        foreach (Match label in LabeledLine.Matches(text))
        {
            if (label.Index < position) continue;
            if (label.Index >= limit) break;

            var bodyStart = label.Index + label.Length;
            var raw = label.Groups["ability"].Success ? label.Groups["ability"].Value : "";
            var blockScoped = label.Groups["slot"].Success || BlockAbilities.Contains(raw);
            var end = blockScoped ? text.Length : LineSectionEnd(text, bodyStart);
            var next = AnyLabel.Match(text, bodyStart);
            if (next.Success && next.Index < end) end = next.Index;

            var body = Normalize(text[bodyStart..end]).Trim();
            if (label.Groups["slot"].Success)
                sections.Add(new(SectionKind.Slot, SlotKey(label.Groups["slot"].Value), body));
            else if (label.Groups["ability"].Success)
                sections.Add(new(SectionKind.Ability, AbilityName(raw), body));
            else
                sections.Add(new(SectionKind.Ignored, label.Value, body));

            rest.Append(text, position, label.Index - position).Append(' ');
            position = end;
        }
        rest.Append(text, position, text.Length - position);
        return (rest.ToString(), sections);
    }

    /// <summary>Where a one-line section ends: its line, the next line when the label has nothing after it, and wrapped lines.</summary>
    private static int LineSectionEnd(string text, int bodyStart)
    {
        var end = LineEnd(text, bodyStart);
        if (string.IsNullOrWhiteSpace(text[bodyStart..end]))
            end = LineEnd(text, NextLineStart(text, end));
        while (true)
        {
            var next = NextLineStart(text, end);
            if (next >= text.Length || !char.IsLower(text[next])) return end;
            end = LineEnd(text, next);
        }
    }

    private static int LineEnd(string text, int from)
    {
        while (from < text.Length && text[from] is not ('\r' or '\n')) from++;
        return from;
    }

    private static int NextLineStart(string text, int lineEnd)
    {
        while (lineEnd < text.Length && text[lineEnd] is '\r' or '\n') lineEnd++;
        return lineEnd;
    }

    /// <summary>The gear slot key a slot label names: FFXI's ear1 is the left ear, ear2 the right ear.</summary>
    private static string SlotKey(string label) => label.ToLowerInvariant() switch
    {
        "left ear" => "ear1",
        "right ear" => "ear2",
        _ => "main",
    };

    /// <summary>The ability a label names, without quotes and in the game's case ("\"High Jump\"" is "High Jump").</summary>
    private static string AbilityName(string raw)
    {
        var name = Regex.Replace(raw.Trim('"'), @"\s+", " ");
        return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name.ToLowerInvariant());
    }

    private static string CastingText(string text)
    {
        var cut = CastingConditionalStart.Match(text);
        return cut.Success ? text[..cut.Index] : text;
    }

    /// <summary>The casting-speed stats of the main text (see <see cref="SpellcastingTime"/>); first value per key.</summary>
    private static Dictionary<string, double> ReadCasting(string text)
    {
        var found = new Dictionary<string, double>();
        text = CastingText(text);

        foreach (Match match in SpellcastingTime.Matches(text))
            found.TryAdd(CastingKey(match.Groups["type"].Value, "Spellcasting Time", match), -Amount(match));
        foreach (Match match in SpellRecast.Matches(text))
            found.TryAdd(CastingKey(match.Groups["type"].Value, "Recast", match), -Amount(match));

        var generic = GenericSpellcastingTime.Match(text);
        if (generic.Success)
            found.TryAdd(CastingKey("", "Spellcasting Time", generic), -Amount(generic));

        var quick = QuickCast.Match(text);
        if (quick.Success)
            found["Quick Cast%"] = Number(quick);
        return found;
    }

    private static double Amount(Match match) =>
        double.Parse(match.Groups["n"].Value, NumberStyles.None, CultureInfo.InvariantCulture);

    private static string CastingKey(string type, string stat, Match match)
    {
        var name = string.Join(' ', new[] { CultureInfo.InvariantCulture.TextInfo.ToTitleCase(type.ToLowerInvariant()), stat }
            .Where(part => part.Length > 0));
        return name + (match.Groups["pct"].Success ? "%" : " (s)");
    }

    // ---- Unity Ranking and weather lines ----

    /// <summary>The weather a weather line's first word names, as a storm element; null for anything else.</summary>
    private static readonly Dictionary<string, string> WeatherWords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Fire"] = "Fire", ["Hot"] = "Fire",
        ["Ice"] = "Ice", ["Snowy"] = "Ice", ["Blizzard"] = "Ice",
        ["Wind"] = "Wind", ["Windy"] = "Wind",
        ["Earth"] = "Earth", ["Sandy"] = "Earth", ["Dusty"] = "Earth",
        ["Thunder"] = "Thunder", ["Thundery"] = "Thunder", ["Lightning"] = "Thunder",
        ["Water"] = "Water", ["Rainy"] = "Water",
        ["Light"] = "Light", ["Sunny"] = "Light",
        ["Dark"] = "Dark", ["Gloomy"] = "Dark",
    };

    // "Rainy weather:", "Fire elemental weather:", "Weather:", "Depending on day or weather:", "Same elemental magic as weather:".
    // The line's text is the rest of the line, or the next line when nothing follows the colon.
    private static readonly Regex WeatherLine = new(
        @"(?<=^|\s)(?:(?<word>[A-Za-z]+)\s+)?(?:elemental\s+)?weather:[ \t]*(?<body>[^\r\n]*)",
        Options);

    private static readonly Regex UnityStart = Rx(@"Unity Ranking:");

    // What ends a Unity Ranking line: the next conditional block (Pet/Avatar values are not the player's).
    private static readonly Regex UnityEnd = Rx(
        @"(?:Set:|On\s+(?:\w+days?|\w+\s+day)\b|Latent effect:|Pet:|Avatar:|Automaton:|Wyvern:|Luopan:|Additional effect|Daytime:|Nighttime:|Dispense:|Aftermath|Unity Ranking:)" +
        "|" + AnyLabelPattern);

    // A stat whose name ends a longer unquoted name ("Magic Accuracy", "Ranged Attack", "Physical Damage taken").
    // Quoted names ("Double Attack") are safe: the closing quote stops the value match.
    private const string NotLonger = @"(?<![A-Za-z])(?<!(?:Magic|Ranged|Mag\.|Rng\.|Physical|Breath|Absorbs|Synergy|Spell)\s)";

    // Value: "+30", "-3", "+1～8" (the top of a Unity range), "+3～4%".
    private const string Value = @"\s*([+-])\s*(\d+)(?:\s*[～~]\s*(\d+))?";

    /// <summary>
    /// Stat names as conditional lines write them, keyed by the gear JSON keys: the parser's keys above and the
    /// keys <see cref="MissingGearImporter"/> gives description stats.
    /// </summary>
    private static readonly (string Key, Regex Pattern)[] ConditionalStats =
    [
        ("Cure Potency II", Rx("\"Cure\" potency\\s*II" + Value)),
        ("Cure Potency", Rx("\"Cure\" potency(?!\\s*II)" + Value)),
        ("Healing Magic Skill", Rx("Healing magic skill" + Value)),
        ("Fast Cast", Rx("\"Fast Cast\"" + Value)),
        ("Conserve MP", Rx("\"Conserve MP\"" + Value)),
        ("Enmity", Rx(NotLonger + "Enmity" + Value)),
        ("Refresh", Rx("\"Refresh\"" + Value)),
        ("Regen", Rx("\"Regen\"" + Value)),
        ("Magic Evasion", Rx(@"(?:Magic Evasion|Mag\. Eva\.)" + Value)),
        ("Evasion", Rx(NotLonger + @"(?:Evasion|Eva\.)" + Value)),
        ("PDT", Rx(@"Physical Damage taken" + Value)),
        ("MDT", Rx(@"Magic Damage taken" + Value)),
        ("DT", Rx(NotLonger + @"Damage taken" + Value)),
        ("Defense", Rx(@"(?<![A-Za-z])DEF:\s*([+-]?)\s*(\d+)(?:\s*[～~]\s*(\d+))?")),
        ("HP%", Rx(NotLonger + "HP" + Value + @"\s*%")),
        ("MP%", Rx(NotLonger + "MP" + Value + @"\s*%")),
        ("HP", Rx(NotLonger + "HP" + Value + @"(?![\d～~]|\s*%)")),
        ("MP", Rx(NotLonger + "MP" + Value + @"(?![\d～~]|\s*%)")),
        ("STR", Rx(NotLonger + "STR" + Value)),
        ("DEX", Rx(NotLonger + "DEX" + Value)),
        ("VIT", Rx(NotLonger + "VIT" + Value)),
        ("AGI", Rx(NotLonger + "AGI" + Value)),
        ("INT", Rx(NotLonger + "INT" + Value)),
        ("MND", Rx(NotLonger + "MND" + Value)),
        ("CHR", Rx(NotLonger + "CHR" + Value)),
        ("Magic Accuracy", Rx(@"(?:Magic Accuracy|Magic Acc\.|Mag\. Acc\.)" + Value)),
        ("Ranged Accuracy", Rx(@"(?:Ranged Accuracy|Rng\. Acc\.)" + Value)),
        ("Ranged Attack", Rx(@"(?:Ranged Attack|Rng\. Atk\.)" + Value)),
        ("Accuracy", Rx(NotLonger + @"(?:Accuracy|Acc\.)" + Value)),
        ("Attack", Rx(NotLonger + @"(?:Attack|Atk\.)" + Value)),
        ("Magic Attack", Rx("\"Magic Atk\\. Bonus\"" + Value)),
        ("Magic Damage", Rx(@"Magic Damage(?!\s*taken)" + Value)),
        ("Magic Defense", Rx("\"Magic Def\\. Bonus\"" + Value)),
        ("Store TP", Rx("\"Store TP\"" + Value)),
        ("Dual Wield", Rx("\"Dual Wield\"" + Value)),
        ("DA", Rx("\"Double Attack\"" + Value)),
        ("TA", Rx("\"Triple Attack\"" + Value)),
        ("QA", Rx("\"Quadruple Attack\"" + Value)),
        ("Gear Haste", Rx(NotLonger + "Haste" + Value)),
        ("Subtle Blow", Rx("\"Subtle Blow\"" + Value)),
        ("Crit Rate", Rx("Critical hit rate" + Value)),
        ("Crit Damage", Rx("Critical hit damage" + Value)),
        ("Weapon Skill Damage", Rx("Weapon skill damage" + Value)),
        ("PDL", Rx("Physical damage limit" + Value)),
        ("Skillchain Bonus", Rx("\"Skillchain Bonus\"" + Value)),
        ("TP Bonus", Rx("\"TP Bonus\"" + Value)),
        ("Counter", Rx("\"Counter\"" + Value)),
        ("Recycle", Rx("\"Recycle\"" + Value)),
        ("Enhancing Magic Duration", Rx("Enhancing magic duration" + Value)),
        ("Regen Potency Received", Rx("Potency of \"Regen\" effects?\\s+received" + Value)),
        ("Blood Pact Damage", Rx("\"Blood Pact\" damage" + Value)),
        .. SkillStats(),
    ];

    /// <summary>Combat and magic skills ("Katana skill +12" is "Katana Skill"), named as the gear data names them.</summary>
    private static IEnumerable<(string Key, Regex Pattern)> SkillStats()
    {
        (string Key, string Text)[] skills =
        [
            ("Hand-to-Hand Skill", "Hand-to-Hand"), ("Dagger Skill", "Dagger"), ("Great Sword Skill", "Great Sword"),
            ("Sword Skill", "(?<!Great )Sword"), ("Great Axe Skill", "Great Axe"), ("Axe Skill", "(?<!Great )Axe"),
            ("Scythe Skill", "Scythe"), ("Polearm Skill", "Polearm"), ("Great Katana Skill", "Great Katana"),
            ("Katana Skill", "(?<!Great )Katana"), ("Club Skill", "Club"), ("Staff Skill", "Staff"), ("Archery Skill", "Archery"),
            ("Marksmanship Skill", "Marksmanship"), ("Throwing Skill", "Throwing"), ("Shield Skill", "Shield"),
            ("Parrying Skill", "Parrying"), ("Enhancing Magic Skill", "Enhancing magic"), ("Enfeebling Magic Skill", "Enfeebling magic"),
            ("Elemental Magic Skill", "Elemental magic"), ("Dark Magic Skill", "Dark magic"), ("Divine Magic Skill", "Divine magic"),
            ("Summoning Magic Skill", "Summoning magic"), ("Blue Magic Skill", "Blue magic"), ("Ninjutsu Skill", "Ninjutsu"),
            ("Singing Skill", "Singing"), ("String Instrument Skill", "String instrument"), ("Wind Instrument Skill", "Wind instrument"),
            ("Geomancy Skill", "Geomancy"), ("Handbell Skill", "Handbell"),
        ];
        return skills.Select(s => (s.Key, Rx(@"(?<![A-Za-z-])" + s.Text + " skill" + Value)));
    }

    private static readonly Regex ConditionalElementResist =
        Rx("≺Element:\\s*(Fire|Ice|Air|Wind|Earth|Thunder|Lightning|Water|Light|Dark)≻" + Value);

    private static string Normalize(string text) => Regex.Replace(text, @"\s*[\r\n]+\s*", " ");

    /// <summary>The description without its weather lines, and each weather line's element (null if none) and text.</summary>
    private static (string Remaining, List<(string? Element, string Text)> Lines) ExtractWeatherLines(string description)
    {
        var lines = new List<(string? Element, string Text)>();
        var rest = new System.Text.StringBuilder();
        var position = 0;
        foreach (Match match in WeatherLine.Matches(description))
        {
            if (match.Index < position) continue;
            var end = match.Index + match.Length;
            var body = match.Groups["body"].Value;
            if (string.IsNullOrWhiteSpace(body))
            {
                // "Light weather:\nPhysical Damage taken-2%": the stats are on the next line.
                var next = end;
                while (next < description.Length && description[next] is '\r' or '\n') next++;
                var lineEnd = next;
                while (lineEnd < description.Length && description[lineEnd] is not ('\r' or '\n')) lineEnd++;
                body = description[next..lineEnd];
                end = lineEnd;
            }

            var word = match.Groups["word"].Success ? match.Groups["word"].Value : "";
            lines.Add((WeatherWords.GetValueOrDefault(word), Normalize(body)));
            rest.Append(description, position, match.Index - position).Append(' ');
            position = end;
        }
        rest.Append(description, position, description.Length - position);
        return (rest.ToString(), lines);
    }

    /// <summary>The text of the Unity Ranking line, up to the next conditional block; empty when there is none.</summary>
    private static string UnitySegment(string text)
    {
        var start = UnityStart.Match(text);
        if (!start.Success) return "";
        var from = start.Index + start.Length;
        var end = UnityEnd.Match(text, from);
        return Normalize(end.Success ? text[from..end.Index] : text[from..]);
    }

    /// <summary>The stats a conditional line names, first value per stat; a Unity range gives its top value.</summary>
    private static Dictionary<string, double> ReadConditional(string text)
    {
        var stats = new Dictionary<string, double>();
        if (string.IsNullOrWhiteSpace(text)) return stats;

        foreach (var (key, pattern) in ConditionalStats)
        {
            var match = pattern.Match(text);
            if (match.Success)
                stats.TryAdd(key, SignedTop(match));
        }

        foreach (Match match in ConditionalElementResist.Matches(text))
            stats.TryAdd($"{ElementName(match.Groups[1].Value)} Resist", SignedTop(match, 2));

        foreach (var (key, pattern) in AddsEffect)
            if (pattern.IsMatch(text))
                stats.TryAdd(key, 1);

        return stats;
    }

    private static double SignedTop(Match match, int first = 1)
    {
        var top = match.Groups[first + 2].Success ? match.Groups[first + 2].Value : match.Groups[first + 1].Value;
        var value = double.Parse(top, NumberStyles.None, CultureInfo.InvariantCulture);
        return match.Groups[first].Value == "-" ? -value : value;
    }

    private static ParsedItemStats ApplyConditionals(Dictionary<string, double> stats, List<string> unquantified,
        string mainText, string unityText, List<(string? Element, string Text)> weatherLines, string contentText,
        List<Section> sections)
    {
        var unity = ReadConditional(unityText);
        var contentOnly = ReadConditional(contentText);
        var labeled = sections.Where(s => s.Kind != SectionKind.Ignored).ToList();
        if (unity.Count == 0 && weatherLines.Count == 0 && contentOnly.Count == 0 && labeled.Count == 0)
            return new ParsedItemStats(stats, unquantified);

        // The main text's value of any stat, including those only the importer reads (Accuracy, Subtle Blow, ...).
        var mainOther = ReadConditional(mainText);
        double? MainValue(string key) =>
            stats.TryGetValue(key, out var v) ? v : mainOther.TryGetValue(key, out var o) ? o : null;

        var cleared = new List<string>();
        foreach (var (key, top) in unity)
        {
            var total = (MainValue(key) ?? 0) + top;
            if (total != 0) stats[key] = total;
            else
            {
                stats.Remove(key);
                cleared.Add(key);
            }
        }

        // A stat only a conditional block names has no base value (an older import read it as one).
        void ClearIfOnlyConditional(string key)
        {
            if (!unity.ContainsKey(key) && MainValue(key) is null && !cleared.Contains(key))
                cleared.Add(key);
        }

        foreach (var key in contentOnly.Keys)
            ClearIfOnlyConditional(key);

        var weather = new SortedDictionary<string, IReadOnlyDictionary<string, double>>(StringComparer.Ordinal);
        foreach (var (element, line) in weatherLines)
        {
            var lineStats = ReadConditional(line);
            foreach (var key in lineStats.Keys)
                ClearIfOnlyConditional(key);

            if (element is null || lineStats.Count == 0) continue;
            AddAll(weather, element, lineStats);
        }

        var ability = new SortedDictionary<string, IReadOnlyDictionary<string, double>>(StringComparer.Ordinal);
        var slot = new SortedDictionary<string, IReadOnlyDictionary<string, double>>(StringComparer.Ordinal);
        foreach (var section in labeled)
        {
            var sectionStats = ReadConditional(section.Text);
            if (section.Kind == SectionKind.Ability)
            {
                // "Arts: casting time -13%" is the ability's "Spellcasting Time%"; the old flat key ("Arts Spellcasting Time%") goes.
                var casting = AbilitySpellcastingTime.Match(section.Text);
                if (casting.Success)
                {
                    sectionStats[CastingKey("", "Spellcasting Time", casting)] = -Amount(casting);
                    var flatKey = CastingKey(section.Name, "Spellcasting Time", casting);
                    if (!cleared.Contains(flatKey)) cleared.Add(flatKey);
                }
            }

            foreach (var key in sectionStats.Keys)
                ClearIfOnlyConditional(key);
            if (sectionStats.Count > 0)
                AddAll(section.Kind == SectionKind.Ability ? ability : slot, section.Name, sectionStats);
        }

        return new ParsedItemStats(stats, unquantified)
        {
            Unity = unity,
            Weather = new Dictionary<string, IReadOnlyDictionary<string, double>>(weather),
            Ability = new Dictionary<string, IReadOnlyDictionary<string, double>>(ability),
            Slot = new Dictionary<string, IReadOnlyDictionary<string, double>>(slot),
            Cleared = cleared,
        };
    }

    /// <summary>Adds <paramref name="add"/> to the stats under <paramref name="name"/>; the first value of a key wins.</summary>
    private static void AddAll(SortedDictionary<string, IReadOnlyDictionary<string, double>> into, string name,
        IReadOnlyDictionary<string, double> add)
    {
        var merged = into.TryGetValue(name, out var existing)
            ? new Dictionary<string, double>(existing)
            : new Dictionary<string, double>();
        foreach (var (key, value) in add)
            merged.TryAdd(key, value);
        into[name] = merged;
    }

    private static Regex Rx(string pattern) => new(pattern, Options);

    private static double Number(Match match, int group = 1) =>
        double.Parse(match.Groups[group].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);

    private static void AddUnquantified(List<string> list, string key)
    {
        if (!list.Contains(key))
            list.Add(key);
    }

    private static string Capitalize(string value) =>
        char.ToUpperInvariant(value[0]) + value[1..].ToLowerInvariant();

    private static string ElementName(string value) => Capitalize(value) switch
    {
        "Air" => "Wind",
        "Thunder" => "Lightning",
        var element => element,
    };
}
