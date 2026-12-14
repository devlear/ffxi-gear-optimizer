namespace FFXIGearOptimizer.Core.Jobs.Services;

public static class TraitServiceExtensions
{
    public const string DualWield = "Dual Wield";

    public static async Task<bool> HasDualWieldAsync(this ITraitService traits, string? mainJob, int mainLevel, string? subJob, int subLevel)
    {
        ArgumentNullException.ThrowIfNull(traits);
        if (!string.IsNullOrWhiteSpace(mainJob) && (await traits.GetActiveTraitsAsync(mainJob, mainLevel)).Any(t => t.Name == DualWield))
            return true;
        return !string.IsNullOrWhiteSpace(subJob) && (await traits.GetActiveTraitsAsync(subJob, subLevel)).Any(t => t.Name == DualWield);
    }
}
