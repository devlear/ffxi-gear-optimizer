using AwesomeAssertions;
using FFXIGearOptimizer.Core.Builder;

namespace FFXIGearOptimizer.Tests.Builder;

public class BuilderStatCatalogTests
{
    private static readonly string[] Elements = { "Fire", "Ice", "Wind", "Earth", "Lightning", "Water", "Light", "Dark" };

    private static readonly string[] Ailments =
    {
        "Silence", "Paralyze", "Sleep", "Petrify", "Stun", "Charm", "Amnesia", "Slow",
        "Bind", "Gravity", "Poison", "Blind", "Virus", "Curse", "Death"
    };

    [Fact]
    public void Catalog_KeepsEveryExistingId()
    {
        var expected = new List<string>
        {
            "Physical Reduction", "Magic Reduction", "Cure Potency", "Cure Potency II", "Fast Cast", "SIRD",
            "Enmity", "MND", "HP", "MP", "Evasion", "Magic Evasion", "Magic Defense Bonus",
            "Healing Magic Skill", "Conserve MP", "Refresh", "Regen", "Regen Potency", "Regen Duration",
            "Enhancing Magic Duration", "Cure MP Conversion", "Divine Benison", "Cure Potency Received",
            "Resist All Status", "Absorb Magic Chance", "Annul Magic Chance", "Annul Physical Chance"
        };
        expected.AddRange(Elements.Select(e => $"{e} Resist"));
        expected.AddRange(Ailments.Select(a => $"Resist {a}"));
        expected.AddRange(Elements.Select(e => $"{e} Absorb Chance"));

        var ids = BuilderStatCatalog.All.Select(s => s.Id).ToList();

        ids.Should().Contain(expected);
        BuilderStatCatalog.Get("Magic Defense Bonus").SourceKeys.Should().Equal("Magic Defense");
        BuilderStatCatalog.Get("Resist Silence").SourceKeys.Should().Equal("Resist Silence", "Resist All Status");
        BuilderStatCatalog.Get("Fire Absorb Chance").SourceKeys.Should().Equal("Absorb Fire Chance");
        BuilderStatCatalog.Get("HP").SourceKeys.Should().Equal("HP", "HP%");
        BuilderStatCatalog.Get("Physical Reduction").Sign.Should().Be(-1);
        BuilderStatCatalog.Get("Magic Reduction").Sign.Should().Be(-1);
        BuilderStatCatalog.Get("Cure Potency").Sign.Should().Be(1);
    }

    [Fact]
    public void Catalog_IdsUnique_AndEveryEntryHasAGroup()
    {
        string[] groups =
        [
            BuilderStatCatalog.Attributes, BuilderStatCatalog.Melee, BuilderStatCatalog.Ranged,
            BuilderStatCatalog.WeaponSkills, BuilderStatCatalog.MagicOffense, BuilderStatCatalog.Casting,
            BuilderStatCatalog.Healing, BuilderStatCatalog.Defense, BuilderStatCatalog.Resistances,
            BuilderStatCatalog.Skills, BuilderStatCatalog.Pet, BuilderStatCatalog.JobSpecific,
        ];

        BuilderStatCatalog.All.Select(s => s.Id).Should().OnlyHaveUniqueItems();
        BuilderStatCatalog.All.Should().OnlyContain(s => groups.Contains(s.Category));
    }

    [Fact]
    public void Reductions_AreNegativeSignedSeparateEntries()
    {
        foreach (var key in new[] { "DT", "PDT", "MDT", "BDT", "PDT2", "MDT2" })
        {
            var def = BuilderStatCatalog.Get(key);
            def.Sign.Should().Be(-1, key);
            def.DisplayName.Should().Be($"{key} (reduction)");
            def.Category.Should().Be(BuilderStatCatalog.Defense);
        }
    }

    [Fact]
    public void Catalog_Get_UnknownId_Throws()
    {
        var act = () => BuilderStatCatalog.Get("Nope");
        act.Should().Throw<KeyNotFoundException>();
    }

    [Fact]
    public void Catalog_DefaultCaps()
    {
        var caps = new Dictionary<string, double>
        {
            ["Physical Reduction"] = 50, ["Magic Reduction"] = 50, ["Cure Potency"] = 50, ["Cure Potency II"] = 30,
            ["Fast Cast"] = 80, ["SIRD"] = 256, ["Gear Haste"] = 256, ["Quick Cast%"] = 10,
        };

        foreach (var (id, cap) in caps)
            BuilderStatCatalog.Get(id).DefaultCap.Should().Be(cap, id);
        BuilderStatCatalog.Get("Weapon Skill Accuracy").DefaultCap.Should().BeNull();
        BuilderStatCatalog.Get("Treasure Hunter").DefaultCap.Should().BeNull();
        BuilderStatCatalog.All.Where(s => !caps.ContainsKey(s.Id)).Should().OnlyContain(s => s.DefaultCap == null);
    }

    [Fact]
    public void Catalog_OnlySirdHasDenominator()
    {
        BuilderStatCatalog.Get("SIRD").Denominator.Should().Be(256);
        BuilderStatCatalog.All.Where(s => s.Id != "SIRD").Should().OnlyContain(s => s.Denominator == null);
    }
}
