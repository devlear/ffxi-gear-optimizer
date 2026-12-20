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

        var caps = new Dictionary<string, double>
        {
            ["Cure Potency"] = 50, ["Cure Potency II"] = 30, ["Fast Cast"] = 80, ["SIRD"] = 256, ["Skillchain Bonus"] = 50,
            ["Subtle Blow"] = 50, ["Subtle Blow II"] = 50, ["Magic Burst Damage"] = 40, ["DA"] = 100,
        };
        var maxIds = new[] { "Absorb Magic Chance", "Annul Magic Chance", "Annul Physical Chance" }
            .Concat(Elements.Select(e => $"{e} Absorb Chance")).ToHashSet();
        foreach (var id in expected.Where(i => i != "Physical Reduction" && i != "Magic Reduction"))
        {
            var def = BuilderStatCatalog.Get(id);
            var keys = id switch
            {
                "Magic Defense Bonus" => new[] { "Magic Defense" },
                "HP" => new[] { "HP", "HP%" },
                _ when id.StartsWith("Resist ") && id != "Resist All Status" => new[] { id, "Resist All Status" },
                _ when id.EndsWith(" Absorb Chance") => new[] { $"Absorb {id.Split(' ')[0]} Chance" },
                _ => new[] { id },
            };
            def.SourceKeys.Should().Equal(keys, id);
            def.Sign.Should().Be(1, id);
            def.DefaultCap.Should().Be(caps.TryGetValue(id, out var cap) ? cap : null, id);
            def.Aggregation.Should().Be(maxIds.Contains(id) ? StatAggregation.Max : StatAggregation.Sum, id);
        }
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
    public void Groups_FollowTheSpecLists()
    {
        var spec = new Dictionary<string, string[]>
        {
            [BuilderStatCatalog.Attributes] = ["STR", "DEX", "VIT", "AGI", "INT", "MND", "CHR", "HP", "MP", "MP%"],
            [BuilderStatCatalog.Melee] =
            [
                "Accuracy", "Attack", "Gear Haste", "Store TP", "Dual Wield", "DA", "TA", "QA", "Crit Rate",
                "Crit Damage", "Subtle Blow", "Subtle Blow II", "Zanshin", "Counter", "Martial Arts", "Kick Attacks",
                "Double Damage%", "Regain"
            ],
            [BuilderStatCatalog.Ranged] =
            [
                "Ranged Accuracy", "Ranged Attack", "Snapshot", "Rapid Shot", "Double Shot", "Triple Shot", "Barrage",
                "True Shot", "Recycle"
            ],
            [BuilderStatCatalog.WeaponSkills] =
            [
                "Weapon Skill Damage", "Weapon Skill Accuracy", "TP Bonus", "PDL", "Skillchain Bonus",
                "Elemental WS Damage%"
            ],
            [BuilderStatCatalog.MagicOffense] =
            [
                "Magic Accuracy", "Magic Accuracy Skill", "Magic Attack", "Magic Damage", "Magic Burst Damage",
                "Magic Burst Damage II", "Magic Burst Accuracy", "Elemental Bonus", "Fire Elemental Bonus",
                "Occult Acumen", "Ninjutsu Magic Attack", "Drain and Aspir Potency%"
            ],
            [BuilderStatCatalog.Casting] =
            [
                "Fast Cast", "Quick Cast%", "Cure Spellcasting Time%", "Elemental Magic Spellcasting Time%",
                "Song Spellcasting Time%", "Utsusemi Spellcasting Time%", "Healing Magic Spellcasting Time%",
                "Enhancing Magic Spellcasting Time%", "Enfeebling Magic Spellcasting Time%",
                "Dark Magic Spellcasting Time%", "Blue Magic Spellcasting Time%", "Stoneskin Spellcasting Time%",
                "Elemental Magic Recast%", "Blue Magic Recast%", "Healing Magic Recast%", "Ninjutsu Recast%",
                "Song Recast (s)", "Ninjutsu Recast (s)", "Conserve MP", "SIRD", "Cast Time", "Recast"
            ],
            [BuilderStatCatalog.Healing] =
            [
                "Cure Potency", "Cure Potency II", "Cure Potency Received", "Cure MP Conversion", "Divine Benison",
                "Waltz Potency", "Regen", "Regen Potency", "Regen Duration", "Refresh", "Enhancing Magic Duration",
                "Phalanx Received", "All Songs"
            ],
            [BuilderStatCatalog.Defense] =
            [
                "Defense", "Evasion", "Magic Evasion", "Magic Defense Bonus", "DT", "PDT", "MDT", "BDT", "PDT2",
                "MDT2", "Shield Block Rate", "Parrying Rate", "Absorb Magic Chance", "Annul Magic Chance",
                "Annul Physical Chance", "Fire Absorb Chance", "Enmity"
            ],
            [BuilderStatCatalog.Resistances] =
            [
                "Fire Resist", "Dark Resist", "Resist All Status", "Resist Silence", "Resist Charm",
                "Resist Poison", "Occ. Resist Status Ailments"
            ],
            [BuilderStatCatalog.JobSpecific] =
            [
                "Treasure Hunter", "Phantom Roll", "Daken", "Sneak Attack Bonus", "Trick Attack Bonus", "Fencer",
                "Hasso+ JA Haste", "Futae Bonus"
            ],
        };

        var ids = BuilderStatCatalog.All.Select(s => s.Id).ToHashSet();
        var wrong = spec.SelectMany(g => g.Value.Select(id => (Group: g.Key, Id: id)))
            .Where(x => ids.Contains(x.Id) && BuilderStatCatalog.Get(x.Id).Category != x.Group)
            .Select(x => $"{x.Id}: expected {x.Group}, was {BuilderStatCatalog.Get(x.Id).Category}");

        wrong.Should().BeEmpty();
    }

    [Fact]
    public void Skills_AreInTheSkillsGroup()
    {
        BuilderStatCatalog.Get("Sword Skill").Category.Should().Be(BuilderStatCatalog.Skills);
        BuilderStatCatalog.Get("Healing Magic Skill").Category.Should().Be(BuilderStatCatalog.Skills);
    }

    [Fact]
    public void PetDamageTaken_FollowsTheReductionConvention()
    {
        foreach (var id in new[] { "Pet DT", "Pet PDT", "Pet MDT" })
        {
            var def = BuilderStatCatalog.Get(id);
            def.Sign.Should().Be(-1, id);
            def.DisplayName.Should().Be($"{id} (reduction)");
            def.Category.Should().Be(BuilderStatCatalog.Pet);
            def.SourceKeys.Should().Equal(id, $"Pet:{id["Pet ".Length..]}");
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
            ["Cure Potency"] = 50, ["Cure Potency II"] = 30,
            ["Fast Cast"] = 80, ["SIRD"] = 256, ["Gear Haste"] = 25, ["Quick Cast%"] = 10, ["Skillchain Bonus"] = 50,
            ["Subtle Blow"] = 50, ["Subtle Blow II"] = 50, ["Subtle Blow Total"] = 75, ["Magic Burst Damage"] = 40, ["DA"] = 100,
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
