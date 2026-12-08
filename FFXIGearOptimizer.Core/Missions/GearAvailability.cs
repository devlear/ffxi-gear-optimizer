using FFXIGearOptimizer.Core.Gear;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.Core.Missions;

/// <summary>
/// The gear a character can have, as both optimizers filter it: of each exclusive reward group (<see cref="MissionCatalog"/>)
/// only the picked item, and Odyssey gear (<see cref="OdysseyCatalog"/>) only up to the character's rank caps. It travels on
/// the optimizer requests (and so, on the hill climb's request, to the Web Workers), so it is plain data; a null availability
/// on a request means no filter.
/// </summary>
/// <param name="RewardPicks">Exclusive reward group id → the picked item's name.</param>
/// <param name="OdysseyRank">The Odyssey rank cap (15, 20, 25, 30); null allows no Odyssey gear at all, not even R0.</param>
/// <param name="NyameRank">The cap for the <see cref="OdysseyCatalog.Nyame"/> family, which has its own rank; null allows no Nyame gear.</param>
/// <param name="SuggestRewards">True: every reward group item is allowed (no character, so the optimizer suggests picks).</param>
public sealed record GearAvailability(IReadOnlyDictionary<string, string> RewardPicks, int? OdysseyRank, int? NyameRank, bool SuggestRewards)
{
    /// <summary>No character: every reward is suggested and Odyssey and Nyame gear is allowed up to R30.</summary>
    public static GearAvailability NoCharacter { get; } = new(new Dictionary<string, string>(), 30, 30, SuggestRewards: true);

    /// <summary>The character's picks (a copy, so later edits to the character do not change it) and rank caps.</summary>
    public static GearAvailability ForCharacter(Character c)
    {
        ArgumentNullException.ThrowIfNull(c);
        return new(new Dictionary<string, string>(c.RewardPicks, StringComparer.OrdinalIgnoreCase), c.OdysseyRank, c.NyameRank,
            SuggestRewards: false);
    }

    /// <summary>
    /// True when the character can have <paramref name="item"/>: a reward group item only when rewards are suggested or its
    /// base name is the group's pick (so the pick's variants stay), and an Odyssey item only when its rank is at most its cap.
    /// </summary>
    public bool Allows(GearItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (!SuggestRewards && MissionCatalog.GroupOf(item.Name) is { } group)
        {
            if (!RewardPicks.TryGetValue(group.Id, out var pick)
                || !string.Equals(SetBonusCatalog.BaseName(pick), SetBonusCatalog.BaseName(item.Name), StringComparison.OrdinalIgnoreCase))
                return false;
        }

        if (OdysseyCatalog.TryGetRank(item, out var family, out var rank))
        {
            var cap = family == OdysseyCatalog.Nyame ? NyameRank : OdysseyRank;
            if (cap is not int c || rank > c) return false;
        }

        return true;
    }
}
