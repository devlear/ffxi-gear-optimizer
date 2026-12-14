using AwesomeAssertions;
using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Models;
using Xunit;

namespace FFXIGearOptimizer.Tests.Gear;

public class GearCompatibilityTests
{
    private static GearItem Item(string name, string type, string skill = "") =>
        new() { Name = name, Type = type, SkillType = skill };

    private static readonly GearItem TwoHander = Item("Staff A", "Weapon", "Staff");
    private static readonly GearItem OneHander = Item("Sword A", "Weapon", "Sword");
    private static readonly GearItem OneHander2 = Item("Sword B", "Weapon", "Sword");
    private static readonly GearItem H2H = Item("Fists", "Weapon", "Hand-to-Hand");
    private static readonly GearItem Grip = Item("Grip A", "Grip");
    private static readonly GearItem Shield = Item("Shield A", "Shield");

    [Fact]
    public void Is2H_And_Is1H_ClassifyBySkillType()
    {
        GearCompatibility.Is2H(TwoHander).Should().BeTrue();
        GearCompatibility.Is1H(TwoHander).Should().BeFalse();
        GearCompatibility.Is1H(OneHander).Should().BeTrue();
        GearCompatibility.Is2H(OneHander).Should().BeFalse();
    }

    public static IEnumerable<object?[]> WeaponPairCases()
    {
        yield return new object?[] { "2H+grip", TwoHander, Grip, false, true };
        yield return new object?[] { "2H+shield", TwoHander, Shield, false, false };
        yield return new object?[] { "1H+shield", OneHander, Shield, false, true };
        yield return new object?[] { "1H+1H no DW", OneHander, OneHander2, false, false };
        yield return new object?[] { "1H+1H with DW", OneHander, OneHander2, true, true };
        yield return new object?[] { "H2H+shield", H2H, Shield, true, false };
        yield return new object?[] { "H2H+weapon", H2H, OneHander, true, false };
        yield return new object?[] { "grip in main", Grip, null, false, false };

        yield return new object?[] { "1H+untyped staff in sub, DW", OneHander, UntypedStaff, true, false };
        yield return new object?[] { "1H+untyped staff in sub, no DW", OneHander, UntypedStaff, false, false };
        yield return new object?[] { "1H+untyped club in sub, no DW", OneHander, UntypedClub, false, false };
        yield return new object?[] { "1H+untyped club in sub, DW", OneHander, UntypedClub, true, true };
        yield return new object?[] { "1H+untyped H2H in sub, DW", OneHander, UntypedH2H, true, false };
        yield return new object?[] { "untyped 2H main + untyped club sub, DW", UntypedStaff, UntypedClub, true, false };
        yield return new object?[] { "empty main + untyped staff", null, UntypedStaff, true, false };
        yield return new object?[] { "empty main + untyped club, DW", null, UntypedClub, true, false };
        yield return new object?[] { "empty main + typed sword, DW", null, OneHander, true, false };
        yield return new object?[] { "empty main + shield", null, Shield, false, true };
        yield return new object?[] { "empty main + grip", null, Grip, false, false };
        yield return new object?[] { "untyped club main + shield", UntypedClub, Shield, false, true };
        yield return new object?[] { "untyped staff main + grip", UntypedStaff, Grip, false, true };
        yield return new object?[] { "untyped club main + grip", UntypedClub, Grip, false, false };
        yield return new object?[] { "untyped staff main + shield", UntypedStaff, Shield, false, false };
        yield return new object?[] { "empty both", null, null, false, true };
    }

    private static readonly GearItem UntypedStaff = Item("Reikikon", "", "Staff");
    private static readonly GearItem UntypedClub = Item("Gada", "", "Club");
    private static readonly GearItem UntypedH2H = Item("Karambit", "", "Hand-to-Hand");

    [Fact]
    public void IsWeapon_ClassifiesBySkillTypeOrType()
    {
        GearCompatibility.IsWeapon(UntypedStaff).Should().BeTrue();
        GearCompatibility.IsWeapon(UntypedClub).Should().BeTrue();
        GearCompatibility.IsWeapon(UntypedH2H).Should().BeTrue();
        GearCompatibility.IsWeapon(OneHander).Should().BeTrue();
        GearCompatibility.IsWeapon(Grip).Should().BeFalse();
        GearCompatibility.IsWeapon(Shield).Should().BeFalse();
        GearCompatibility.IsWeapon(Item("Shield B", "Shield", "Shield")).Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(WeaponPairCases))]
    public void IsWeaponPairValid_FollowsRules(string label, GearItem? main, GearItem? sub, bool dw, bool expected)
    {
        GearCompatibility.IsWeaponPairValid(main, sub, dw).Should().Be(expected, label);
    }

    [Fact]
    public void IsRangedAmmoValid_MatchesAmmoToRanged()
    {
        var bow = Item("Bow A", "Bow");
        var gun = Item("Gun A", "Gun");
        var throwing = Item("Boomerang A", "Throwing");
        var arrow = Item("Arrow A", "Arrow");

        GearCompatibility.IsRangedAmmoValid(bow, arrow).Should().BeTrue();
        GearCompatibility.IsRangedAmmoValid(gun, arrow).Should().BeFalse();
        GearCompatibility.IsRangedAmmoValid(throwing, arrow).Should().BeFalse();
    }

    private static GearItem Ranged(string name, int dmg, string type = "", string skill = "") =>
        new() { Name = name, Type = type, SkillType = skill, DMG = dmg };

    public static IEnumerable<object?[]> RangedAmmoDataCases()
    {
        var pebble = Item("Crepuscular Pebble", "Ammo");
        var untypedStatAmmo = Item("Staunch Tathlum", "");
        var skillArrow = Item("Chapuli Arrow", "", "Archery");
        var skillBolt = Item("Midrium Bolt", "", "Marksmanship");
        var skillBullet = Item("Midrium Bullet", "", "Marksmanship");
        var typedBullet = Item("Chrono Bullet", "Bullet");

        var archeryBow = Ranged("Tokko Bow", 120, skill: "Archery");
        var bareBow = Ranged("Exalted Bow +1", 206);
        var bareGun = Ranged("Vanir Gun", 100);
        var bareCrossbow = Ranged("Homestead Bowgun", 135);
        var marksmanship = Ranged("Fomalhaut", 120, skill: "Marksmanship");
        var skillThrowing = Ranged("Wingcutter", 65, skill: "Throwing");
        var harp = Ranged("Nibiru Harp", 0);
        var animator = Ranged("Animator P II", 0);
        var typedFlute = Ranged("Eminent Flute", 3, type: "Instrument");
        var typedAnimator = Ranged("Animator P II", 0, type: "Animator");
        var crossbowNamedBow = Ranged("Guglielmo's Bow", 113, type: "Crossbow", skill: "Marksmanship");
        var typedBolt = Item("Midrium Bolt", "Bolt", "Marksmanship");

        yield return new object?[] { "Archery bow + pebble", archeryBow, pebble, false };
        yield return new object?[] { "bare bow + pebble", bareBow, pebble, false };
        yield return new object?[] { "bare gun + stat ammo", bareGun, untypedStatAmmo, false };
        yield return new object?[] { "Marksmanship + pebble", marksmanship, pebble, false };
        yield return new object?[] { "Archery bow + skill arrow", archeryBow, skillArrow, true };
        yield return new object?[] { "bare bow + skill arrow", bareBow, skillArrow, true };
        yield return new object?[] { "bare bow + skill bolt", bareBow, skillBolt, false };
        yield return new object?[] { "Archery bow + bullet", archeryBow, typedBullet, false };
        yield return new object?[] { "bare gun + bullet", bareGun, typedBullet, true };
        yield return new object?[] { "bare gun + arrow", bareGun, skillArrow, false };
        yield return new object?[] { "bowgun + bolt", bareCrossbow, skillBolt, true };
        yield return new object?[] { "typed flute with DMG + stat ammo", typedFlute, untypedStatAmmo, true };
        yield return new object?[] { "typed flute with DMG + arrow", typedFlute, skillArrow, false };
        yield return new object?[] { "typed animator + pebble", typedAnimator, pebble, true };
        yield return new object?[] { "crossbow named Bow + bolt", crossbowNamedBow, typedBolt, true };
        yield return new object?[] { "crossbow named Bow + arrow", crossbowNamedBow, skillArrow, false };
        yield return new object?[] { "bowgun + bullet", bareCrossbow, typedBullet, false };
        yield return new object?[] { "Marksmanship + unnamed-kind bullet", marksmanship, skillBullet, true };
        yield return new object?[] { "Throwing skill + arrow", skillThrowing, skillArrow, false };
        yield return new object?[] { "Throwing skill + pebble", skillThrowing, pebble, false };
        yield return new object?[] { "harp + pebble", harp, pebble, true };
        yield return new object?[] { "animator + stat ammo", animator, untypedStatAmmo, true };
        yield return new object?[] { "harp + arrow", harp, skillArrow, false };
        yield return new object?[] { "no ranged + pebble", null, pebble, true };
        yield return new object?[] { "no ranged + arrow", null, skillArrow, true };
    }

    [Theory]
    [MemberData(nameof(RangedAmmoDataCases))]
    public void IsRangedAmmoValid_HandlesUntypedDataItems(string label, GearItem? ranged, GearItem? ammo, bool expected)
    {
        GearCompatibility.IsRangedAmmoValid(ranged, ammo).Should().Be(expected, label);
    }

    [Fact]
    public void AreExclusive_DetectsDuplicatesAndGroups()
    {
        var medada = Item("Medada's Ring", "Ring");
        var gurebu = Item("Gurebu-Ogurebu's Ring", "Ring");
        var ebers = Item("Ebers Earring +2", "Ear");
        var balder = Item("Balder Earring +1", "Ear");

        GearCompatibility.AreExclusive(medada, Item("Medada's Ring", "Ring")).Should().BeTrue();
        GearCompatibility.AreExclusive(medada, gurebu).Should().BeTrue();
        GearCompatibility.AreExclusive(ebers, balder).Should().BeTrue();
        GearCompatibility.AreExclusive(Item("Stikini Ring +1", "Ring"), Item("Chirich Ring +1", "Ring")).Should().BeFalse();
    }

    [Fact]
    public void HasExclusivityGroup_TrueOnlyForGroupMembers()
    {
        GearCompatibility.HasExclusivityGroup(Item("Medada's Ring", "Ring")).Should().BeTrue();
        GearCompatibility.HasExclusivityGroup(Item("Stikini Ring +1", "Ring")).Should().BeFalse();
    }

    [Fact]
    public void BlocksHead_TrueOnlyForBlockingCloaks()
    {
        GearCompatibility.BlocksHead(Item("Twilight Cloak", "Body")).Should().BeTrue();
        GearCompatibility.BlocksHead(Item("Ebers Bliaut +3", "Body")).Should().BeFalse();
        GearCompatibility.BlocksHead(Item("Lugra Cloak +1", "Body")).Should().BeTrue();
        GearCompatibility.BlocksHead(Item("Onca Suit", "Body")).Should().BeFalse();
        GearCompatibility.BlocksHead(null).Should().BeFalse();
    }

    [Fact]
    public void BlockedSlots_NamesTheSlotsAnItemBlocks()
    {
        GearCompatibility.BlockedSlots(Item("Onca Suit", "Body")).Should().BeEquivalentTo(["hands", "legs", "feet"]);
        GearCompatibility.BlockedSlots(Item("respite cloak", "Body")).Should().BeEquivalentTo(["head"]);
        GearCompatibility.BlockedSlots(Item("Ebers Bliaut +3", "Body")).Should().BeEmpty();
        GearCompatibility.BlockedSlots(null).Should().BeEmpty();
        GearCompatibility.BlocksSlot(Item("Onca Suit", "Body"), "legs").Should().BeTrue();
        GearCompatibility.BlocksSlot(Item("Onca Suit", "Body"), "head").Should().BeFalse();
        GearCompatibility.BlocksAnySlot(Item("Esthete's Hose", "Legs")).Should().BeTrue();
    }

    [Fact]
    public void Conflicts_TrueOnlyWhenABlockedSlotHoldsAnItem()
    {
        var onca = Item("Onca Suit", "Body");
        var pants = Item("Ebers Pantaloons +3", "Legs");
        var hat = Item("Ebers Cap +3", "Head");

        GearCompatibility.Conflicts(new Dictionary<string, GearItem?> { ["body"] = onca, ["legs"] = pants }).Should().BeTrue();
        GearCompatibility.Conflicts(new Dictionary<string, GearItem?> { ["body"] = onca, ["legs"] = null, ["head"] = hat }).Should().BeFalse();
        GearCompatibility.Conflicts(new Dictionary<string, GearItem?> { ["body"] = Item("Lugra Cloak", "Body"), ["head"] = hat }).Should().BeTrue();
        GearCompatibility.Conflicts(new Dictionary<string, GearItem?> { ["body"] = Item("Robe", "Body"), ["head"] = hat, ["legs"] = pants }).Should().BeFalse();
    }

    [Fact]
    public void ConflictsAt_ChecksOnlyTheGivenSlot()
    {
        var set = new Dictionary<string, GearItem?>
        {
            ["body"] = Item("Onca Suit", "Body"),
            ["legs"] = Item("Ebers Pantaloons +3", "Legs"),
            ["head"] = Item("Ebers Cap +3", "Head"),
        };
        GearCompatibility.ConflictsAt(set, "body").Should().BeTrue();
        GearCompatibility.ConflictsAt(set, "legs").Should().BeTrue();
        GearCompatibility.ConflictsAt(set, "head").Should().BeFalse();
        GearCompatibility.ConflictsAt(set, "feet").Should().BeFalse();
    }
}
