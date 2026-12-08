using System.Text.Json;
using AwesomeAssertions;
using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.UI.Shared.Services;

namespace FFXIGearOptimizer.Tests;

public class ItemCardContentTests
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    // As JsonRepository reads the gear files.
    private static GearItem Parse(string json) => JsonSerializer.Deserialize<GearItem>(json, Options)!;

    // Entries copied from FFXIGearOptimizer.Data/data/head.json and ammo.json.
    private static readonly GearItem SwornCrown = Parse("""
        {"Name": "Sworn Crown", "Accuracy": 42, "HP": 141, "Gear Haste": 5, "Magic Accuracy": 42, "Defense": 161, "Attack": 42, "Jobs": ["whm"], "Name2": "Sworn Crown", "IconId": 24137, "Fast Cast": 7, "DT": -7}
        """);
    private static readonly GearItem SwornCrownR30 = Parse("""
        {"Name": "Sworn Crown (R30)", "Accuracy": 72, "HP": 141, "Gear Haste": 5, "Magic Accuracy": 72, "Defense": 161, "Attack": 42, "Jobs": ["whm"], "Name2": "Sworn Crown (R30)", "IconId": 24137, "Fast Cast": 7, "DT": -7, "TA": 6, "Phalanx Received": 4}
        """);
    private static readonly GearItem Coiste = Parse("""{"Name": "Coiste Bodhar", "Attack": 15, "Name2": "Coiste Bodhar"}""");
    private static readonly GearItem CoisteR15 = Parse("""{"Name": "Coiste Bodhar", "Attack": 15, "Store TP": 3, "Name2": "Coiste Bodhar R15"}""");
    private static readonly GearItem MitraPlus1 = Parse("""
        {"Name": "Kaykaus Mitra +1", "MP": 38, "Magic Accuracy": 32, "Name2": "Kaykaus Mitra +1", "Cure Potency": 11}
        """);
    private static readonly GearItem MitraPathB = Parse("""
        {"Name": "Kaykaus Mitra +1 (Path B)", "MP": 118, "Magic Accuracy": 32, "Name2": "Kaykaus Mitra +1 (Path B)", "Cure Potency": 11, "Cure Spellcasting Time%": -7, "Enmity": -6}
        """);

    private static readonly GearItem[] All = [SwornCrown, SwornCrownR30, Coiste, CoisteR15, MitraPlus1, MitraPathB];

    [Fact]
    public void FindBase_UsesTheEntryWithTheSameNameWhoseName2IsItsName()
    {
        ItemCardContent.FindBase(CoisteR15, All).Should().BeSameAs(Coiste);
    }

    [Fact]
    public void FindBase_ForANameWithAVariantSuffix_UsesTheItemNamedWithoutIt()
    {
        ItemCardContent.FindBase(SwornCrownR30, All).Should().BeSameAs(SwornCrown);
        ItemCardContent.FindBase(MitraPathB, All).Should().BeSameAs(MitraPlus1);
    }

    [Fact]
    public void FindBase_ForABaseItem_IsNull()
    {
        ItemCardContent.FindBase(SwornCrown, All).Should().BeNull();
        ItemCardContent.FindBase(Coiste, All).Should().BeNull();
    }

    [Fact]
    public void Augments_AreTheVariantMinusTheBase_InCardOrder()
    {
        ItemCardContent.Augments(SwornCrownR30, SwornCrown).Should().Equal(
            "Accuracy+30", "Magic Accuracy+30", "Triple Attack+6%", "Phalanx Received+4");
    }

    [Fact]
    public void Augments_IncludeNegativeAndNewKeys()
    {
        ItemCardContent.Augments(MitraPathB, MitraPlus1).Should().Equal(
            "MP+80", "Cure Spellcasting Time-7%", "Enmity-6");
    }

    [Fact]
    public void Augments_WithoutABase_AreEmpty()
    {
        ItemCardContent.Augments(SwornCrown, null).Should().BeEmpty();
    }

    [Fact]
    public void Augments_ListedBySlot_AreNumberedAsInGame()
    {
        var item = Parse("""{"Name": "Test Hat", "Name2": "Test Hat A", "Augments": ["Accuracy+30 Mag. Acc.+30", "\"Triple Attack\"+6%"]}""");

        ItemCardContent.Augments(item, null).Should().Equal("[1] Accuracy+30 Mag. Acc.+30", "[2] \"Triple Attack\"+6%");
    }

    [Fact]
    public void DisplayName_IsName2ForAVariant()
    {
        ItemCardContent.DisplayName(CoisteR15).Should().Be("Coiste Bodhar R15");
        ItemCardContent.DisplayName(SwornCrownR30).Should().Be("Sworn Crown (R30)");
        ItemCardContent.DisplayName(new GearItem { Name = "Plain" }).Should().Be("Plain");
    }

    [Fact]
    public void Initials_TakeTheFirstLettersOfTheBaseName()
    {
        ItemCardContent.Initials(SwornCrownR30).Should().Be("SC");
        ItemCardContent.Initials(MitraPathB).Should().Be("KM");
        ItemCardContent.Initials(new GearItem { Name = "Psilomene" }).Should().Be("P");
    }

    private static SetBonusCatalog KaykausCatalog() => SetBonusCatalog.Parse("""
        [
          {"Id": "S33", "Text": "Increases Strength", "Jobs": ["whm"], "Items": ["Ayanmo Zucchetto +2"], "Tiers": {}},
          {"Id": "S45", "Text": "Enhances \"Cure\" potency II effect", "Jobs": ["whm"], "Items": ["Kaykaus Mitra +1", "Kaykaus Bliaut +1", "Kaykaus Cuffs +1", "Kaykaus Tights +1", "Kaykaus Boots +1"], "Tiers": {"2": {"Cure Potency II": 4}, "3": {"Cure Potency II": 6}, "4": {"Cure Potency II": 8}, "5": {"Cure Potency II": 10}}}
        ]
        """);

    [Fact]
    public void SetPage_ShowsTiersAndTheEquippedCount_CountingVariantsAsTheirBase()
    {
        var page = ItemCardContent.SetPage(KaykausCatalog(), "Kaykaus Mitra +1 (Path B)",
            ["Kaykaus Mitra +1 (Path B)", "Kaykaus Bliaut +1", "Kaykaus Cuffs +1 (Path D)", null, "Sworn Crown"]);

        page.Should().ContainSingle();
        var set = page[0];
        set.Text.Should().Be("Enhances \"Cure\" potency II effect");
        set.Equipped.Should().Be(3);
        set.Tiers.Select(t => (t.Pieces, t.Bonus, t.Reached)).Should().Equal(
            (2, "Cure Potency II+4%", false),
            (3, "Cure Potency II+6%", true),
            (4, "Cure Potency II+8%", false),
            (5, "Cure Potency II+10%", false));
    }

    [Fact]
    public void SetPage_BelowTheFirstTier_ReachesNothing()
    {
        var page = ItemCardContent.SetPage(KaykausCatalog(), "Kaykaus Mitra +1", ["Kaykaus Mitra +1"]);

        page.Single().Equipped.Should().Be(1);
        page.Single().Tiers.Should().OnlyContain(t => !t.Reached);
    }

    [Fact]
    public void SetPage_ForAnItemInNoTieredSet_IsEmpty()
    {
        ItemCardContent.SetPage(KaykausCatalog(), "Ayanmo Zucchetto +2", ["Ayanmo Zucchetto +2"]).Should().BeEmpty();
        ItemCardContent.SetPage(KaykausCatalog(), "Sworn Crown", []).Should().BeEmpty();
    }

    [Theory]
    [InlineData(-30, -20, -25, 55, 45, true, false)]
    [InlineData(-25, -50, 0, 25, 50, false, true)]
    [InlineData(0, 0, 0, 0, 0, false, false)]
    [InlineData(5, 0, 0, 0, 0, false, false)]
    public void DamageReduction_SumsDtIntoEachKind_AndCapsAt50(int pdt, int mdt, int dt, int physical, int magic, bool physCapped, bool magicCapped)
    {
        var dr = DamageReduction.From(pdt, mdt, dt);

        dr.Physical.Should().Be(physical);
        dr.Magic.Should().Be(magic);
        dr.PhysicalCapped.Should().Be(physCapped);
        dr.MagicCapped.Should().Be(magicCapped);
    }

    [Fact]
    public void ActiveDebuffs_CountsEachDebuffThatIsSet()
    {
        CommandCenterSummary.ActiveDebuffs(new DebuffState()).Should().Be(0);
        CommandCenterSummary.ActiveDebuffs(new DebuffState
        {
            DiaLevel = "Dia III", DefenseDownEffect = "None", BoxStepLevel = 3, EvasionDownEffect = "Feint", LightShot = true,
        }).Should().Be(4);
    }

    [Fact]
    public void GearSum_AddsAKeyOverTheEquippedItems()
    {
        var a = Parse("""{"Name": "A", "Refresh": 1, "Resist Silence": 10}""");
        var b = Parse("""{"Name": "B", "Refresh": 2}""");

        CommandCenterSummary.GearSum([a, b, null], "Refresh").Should().Be(3);
        CommandCenterSummary.GearSum([a, b], "Resist Silence").Should().Be(10);
    }

    [Fact]
    public void GearSum_BySlot_CountsARightEarStatInEar2Only()
    {
        var beckoner = Parse("""{"Name": "Beck. Earring", "SlotStats": {"ear2": {"Refresh": 3}}}""");

        CommandCenterSummary.GearSum(
            [new KeyValuePair<string, GearItem?>("ear2", beckoner), new KeyValuePair<string, GearItem?>("ear1", null)], "Refresh")
            .Should().Be(3);
        CommandCenterSummary.GearSum([new KeyValuePair<string, GearItem?>("ear1", beckoner)], "Refresh").Should().Be(0);
    }

    [Fact]
    public void EquipmentSlots_AreInGameOrder()
    {
        EquipmentSlots.All.Select(s => s.Key).Should().Equal(
            "main", "sub", "ranged", "ammo", "head", "neck", "ear1", "ear2",
            "body", "hands", "ring1", "ring2", "back", "waist", "legs", "feet");
        EquipmentSlots.CardLabel("ring2").Should().Be("Ring");
        EquipmentSlots.Label("ear1").Should().Be("Ear 1");
    }

    [Fact]
    [Trait("Category", "Data")]
    public void RealData_SwornCrownR30_HasItsRankAugments()
    {
        var store = TestStaticData.Real();
        store.TryGetText("data/head.json", out var json).Should().BeTrue();
        var heads = JsonSerializer.Deserialize<List<GearItem>>(json, Options)!;
        var r30 = heads.Single(h => h.Name == "Sworn Crown (R30)");

        var baseItem = ItemCardContent.FindBase(r30, heads);

        baseItem!.Name.Should().Be("Sworn Crown");
        ItemCardContent.Augments(r30, baseItem).Should().Contain(["Accuracy+30", "Magic Accuracy+30", "Triple Attack+6%"]);
    }
}
