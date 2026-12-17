namespace FFXIGearOptimizer.Core.Gear;

/// <summary>The augmented-item families a character can customize: every piece is a plain shipped entry plus augments.</summary>
public static class CustomizableFamilies
{
    public static IReadOnlyList<string> Pieces { get; } =
    [
        "Cichol's Mantle", "Segomo's Mantle", "Alaunus's Cape", "Taranus's Cape", "Sucellos's Cape", "Toutatis's Cape",
        "Rudianos's Mantle", "Ankou's Mantle", "Artio's Mantle", "Intarabus's Cape", "Belenus's Cape", "Smertrios's Mantle",
        "Andartia's Mantle", "Brigantia's Mantle", "Campestres's Cape", "Rosmerta's Cape", "Camulus's Mantle",
        "Visucius's Mantle", "Senuna's Mantle", "Lugh's Cape", "Nantosuelta's Cape", "Ogma's Cape",
        "Herculean Helm", "Herculean Vest", "Herculean Gloves", "Herculean Trousers", "Herculean Boots",
        "Merlinic Hood", "Merlinic Jubbah", "Merlinic Dastanas", "Merlinic Shalwar", "Merlinic Crackows",
        "Chironic Hat", "Chironic Doublet", "Chironic Gloves", "Chironic Hose", "Chironic Slippers",
        "Valorous Mask", "Valorous Mail", "Valorous Mitts", "Valorous Hose", "Valorous Greaves",
        "Odyssean Helm", "Odyssean Chestplate", "Odyssean Gauntlets", "Odyssean Cuisses", "Odyssean Greaves",
        "Taeon Chapeau", "Taeon Tabard", "Taeon Gloves", "Taeon Tights", "Taeon Boots",
        "Telchine Cap", "Telchine Chasuble", "Telchine Gloves", "Telchine Braconi", "Telchine Pigaches",
        "Helios Band", "Helios Jacket", "Helios Gloves", "Helios Spats", "Helios Boots",
        "Acro Helm", "Acro Surcoat", "Acro Gauntlets", "Acro Breeches", "Acro Leggings",
    ];

    private static readonly HashSet<string> Names = new(Pieces, StringComparer.OrdinalIgnoreCase);

    public static bool Contains(string baseName) => Names.Contains(baseName);
}
