namespace FFXIGearOptimizer.Core.Engine;

public static class PartyBuffCatalog
{
    public static IReadOnlyList<string> Songs { get; } =
    [
        "Honor March", "Victory March", "Advancing March", "Aria of Passion",
        "Valor Minuet V", "Valor Minuet IV", "Valor Minuet III", "Valor Minuet II", "Valor Minuet",
        "Blade Madrigal", "Sword Madrigal",
        "Archer's Prelude", "Hunter's Prelude",
        "Herculean Etude", "Uncanny Etude", "Vital Etude", "Swift Etude", "Sage Etude", "Logical Etude", "Bewitching Etude",
        "Sinewy Etude", "Dextrous Etude", "Vivacious Etude", "Quick Etude", "Learned Etude", "Spirited Etude", "Enchanting Etude",
        "Knight's Minne V", "Knight's Minne IV", "Knight's Minne III", "Knight's Minne II", "Knight's Minne",
        "Army's Paeon VI", "Army's Paeon V", "Army's Paeon IV", "Army's Paeon III", "Army's Paeon II", "Army's Paeon",
        "Mage's Ballad III", "Mage's Ballad II", "Mage's Ballad",
        "Dragonfoe Mambo", "Sheepfoe Mambo",
    ];

    public static IReadOnlyList<string> Rolls { get; } =
    [
        "Allies' Roll", "Beast Roll", "Blitzer's Roll", "Caster's Roll", "Chaos Roll", "Choral Roll", "Companion's Roll",
        "Courser's Roll", "Dancer's Roll", "Drachen Roll", "Evoker's Roll", "Fighter's Roll", "Gallant's Roll", "Healer's Roll",
        "Hunter's Roll", "Magus's Roll", "Monk's Roll", "Ninja Roll", "Puppet Roll", "Rogue's Roll", "Runeist's Roll",
        "Samurai Roll", "Scholar's Roll", "Tactician's Roll", "Warlock's Roll", "Wizard's Roll",
    ];

    public static IReadOnlyList<string> GeoSpells { get; } =
    [
        "Fury", "Precision", "Haste", "Acumen", "Focus", "Attunement", "Barrier", "Voidance", "Fend", "Refresh", "Regen",
        "STR", "DEX", "VIT", "AGI", "INT", "MND", "CHR",
        "Frailty", "Torpor", "Malaise", "Languor",
    ];
}
