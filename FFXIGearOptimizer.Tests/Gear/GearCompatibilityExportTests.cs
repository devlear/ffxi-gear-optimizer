using System.Text.RegularExpressions;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Gear.Import;
using FFXIGearOptimizer.Tests.Data.StaticData;

namespace FFXIGearOptimizer.Tests.Gear;

/// <summary>
/// Proves <see cref="GearCompatibility.SlotBlockingItems"/> against the client exports: every armor item whose
/// description says "Cannot equip ...gear" is in the table with the slots its text names, and every table entry
/// is such an item.
/// </summary>
public partial class GearCompatibilityExportTests
{
    private static readonly string[] ExportFiles = ["ArmorDatExport.xml", "Armor2DatExport.xml", "NewArmorExport.xml"];

    private const int BodyBit = 0x20, LegsBit = 0x80;

    private static readonly Dictionary<string, string> SlotWords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["head"] = "head", ["headgear"] = "head",
        ["hand"] = "hands", ["handgear"] = "hands",
        ["leg"] = "legs", ["leggear"] = "legs",
        ["foot"] = "feet", ["footgear"] = "feet", ["footwear"] = "feet",
    };

    [GeneratedRegex(@"(?:cannot|unable to) equip\s+(?<rest>[^\r\n]*)", RegexOptions.IgnoreCase)]
    private static partial Regex CannotEquip();

    /// <summary>The slots a "Cannot equip ..." phrase names, e.g. "Hand, Leg, or Footgear" -> hands, legs, feet.</summary>
    private static HashSet<string> SlotsNamed(string rest)
    {
        var slots = new HashSet<string>(StringComparer.Ordinal);
        foreach (var word in rest.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var bare = word.Trim(',', '.');
            if (bare.Equals("or", StringComparison.OrdinalIgnoreCase) || bare.Equals("and", StringComparison.OrdinalIgnoreCase)
                || bare.Equals("gear", StringComparison.OrdinalIgnoreCase))
            {
                if (word.EndsWith('.')) break;
                continue;
            }
            if (!SlotWords.TryGetValue(bare, out var slot)) break;
            slots.Add(slot);
            if (word.EndsWith('.')) break;
        }
        return slots;
    }

    private static readonly Dictionary<string, HashSet<string>> SeenInGame = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Onca Suit"] = ["hands", "legs", "feet"],
    };

    private static List<(ExportItem Item, HashSet<string> Blocked)> BlockingExportItems()
    {
        var root = CsprojItemExpander.FindRepoRoot();
        root.Should().NotBeNull("the source tree holds the client exports");
        var dataDir = Path.Combine(root!, "FFXIGearOptimizer.Data", "data");

        var result = new List<(ExportItem, HashSet<string>)>();
        foreach (var file in ExportFiles)
            foreach (var item in ExportItemReader.Read(Path.Combine(dataDir, file)))
            {
                var match = CannotEquip().Match(item.Description);
                if (match.Success) result.Add((item, SlotsNamed(match.Groups["rest"].Value)));
            }
        return result;
    }

    [Fact]
    [Trait("Category", "Data")]
    public void EveryCannotEquipExportItem_IsInTheTable_WithTheSlotsItsTextNames()
    {
        var items = BlockingExportItems();
        items.Should().NotBeEmpty();

        var failures = new List<string>();
        foreach (var (item, blocked) in items)
        {
            if (blocked.Count == 0) failures.Add($"{item.Name}: no slot parsed from \"{item.Description}\"");

            var bits = Convert.ToInt32(item.Slots ?? "0", 16);
            var ownSlot = bits == BodyBit ? "body" : bits == LegsBit ? "legs" : null;
            if (ownSlot == null) failures.Add($"{item.Name}: unexpected equip slots {item.Slots}");
            else if (blocked.Contains(ownSlot)) failures.Add($"{item.Name}: blocks its own slot {ownSlot}");

            var expected = SeenInGame.TryGetValue(item.Name, out var seen) ? seen : blocked;
            if (!GearCompatibility.SlotBlockingItems.TryGetValue(item.Name, out var tableSlots))
                failures.Add($"{item.Name} ({item.SourceFile}): missing from the table");
            else if (!tableSlots.SetEquals(expected))
                failures.Add($"{item.Name}: table blocks [{string.Join(", ", tableSlots)}], expected [{string.Join(", ", expected)}]");
        }
        failures.Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "Data")]
    public void EveryTableEntry_IsACannotEquipExportItem()
    {
        var names = BlockingExportItems().Select(x => x.Item.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        GearCompatibility.SlotBlockingItems.Keys.Where(name => !names.Contains(name)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("Onca Suit", "hands", "legs", "feet")]
    [InlineData("Lugra Cloak", "head")]
    [InlineData("Lugra Cloak +1", "head")]
    [InlineData("Respite Cloak", "head")]
    [InlineData("Cohort Cloak", "head")]
    [InlineData("Cohort Cloak +1", "head")]
    [InlineData("Crepuscular Cloak", "head")]
    [InlineData("Twilight Cloak", "head")]
    [InlineData("Kupo Suit", "legs")]
    [InlineData("Esthete's Hose", "feet")]
    [InlineData("Goblin Suit", "hands", "feet")]
    [InlineData("Botulus Suit", "head", "hands")]
    [InlineData("Boudox's Suit", "hands", "legs", "feet")]
    public void KnownBlockers_BlockTheirSlots(string name, params string[] slots)
    {
        GearCompatibility.SlotBlockingItems[name].Should().BeEquivalentTo(slots);
        GearCompatibility.SlotBlockingItems[name.ToUpperInvariant()].Should().BeEquivalentTo(slots);
    }
}
