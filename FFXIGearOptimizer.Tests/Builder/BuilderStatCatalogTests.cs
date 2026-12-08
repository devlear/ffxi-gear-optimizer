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
    public void Catalog_HasEveryAgreedStat()
    {
        var expected = new List<string>
        {
            "Physical Reduction", "Magic Reduction", "Cure Potency", "Cure Potency II", "Fast Cast", "SIRD",
            "Enmity", "MND", "HP", "MP", "Evasion", "Magic Evasion", "Magic Defense Bonus",
            "Healing Magic Skill", "Conserve MP", "Refresh", "Regen", "Regen Potency", "Regen Duration",
            "Enhancing Magic Duration", "Cure MP Conversion", "Divine Benison", "Cure Potency Received",
            "Resist All Status"
        };
        expected.AddRange(Elements.Select(e => $"{e} Resist"));
        expected.AddRange(Ailments.Select(a => $"Resist {a}"));

        var ids = BuilderStatCatalog.All.Select(s => s.Id).ToList();

        ids.Should().Contain(expected);
        ids.Should().OnlyHaveUniqueItems();
        BuilderStatCatalog.Get("Magic Defense Bonus").SourceKeys.Should().Equal("Magic Defense");
        BuilderStatCatalog.Get("Resist Silence").SourceKeys.Should().Equal("Resist Silence", "Resist All Status");
        BuilderStatCatalog.Get("Physical Reduction").Sign.Should().Be(-1);
        BuilderStatCatalog.Get("Magic Reduction").Sign.Should().Be(-1);
        BuilderStatCatalog.Get("Cure Potency").Sign.Should().Be(1);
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
        BuilderStatCatalog.Get("Physical Reduction").DefaultCap.Should().Be(50);
        BuilderStatCatalog.Get("Magic Reduction").DefaultCap.Should().Be(50);
        BuilderStatCatalog.Get("Cure Potency").DefaultCap.Should().Be(50);
        BuilderStatCatalog.Get("Cure Potency II").DefaultCap.Should().Be(30);
        BuilderStatCatalog.Get("Fast Cast").DefaultCap.Should().Be(80);
        BuilderStatCatalog.Get("SIRD").DefaultCap.Should().Be(256);

        var capped = new[] { "Physical Reduction", "Magic Reduction", "Cure Potency", "Cure Potency II", "Fast Cast", "SIRD" };
        BuilderStatCatalog.All.Where(s => !capped.Contains(s.Id)).Should().OnlyContain(s => s.DefaultCap == null);
    }

    [Fact]
    public void Catalog_OnlySirdHasDenominator()
    {
        BuilderStatCatalog.Get("SIRD").Denominator.Should().Be(256);
        BuilderStatCatalog.All.Where(s => s.Id != "SIRD").Should().OnlyContain(s => s.Denominator == null);
    }
}
