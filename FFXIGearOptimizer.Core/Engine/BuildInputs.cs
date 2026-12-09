using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.Core.Engine;

public sealed record BuildInputs(int MasterLevel, int JobPoints, int MainJobLevel = 99, int? SubJobLevel = null)
{
    public int MeritHP { get; init; } = 15;
    public int MeritMP { get; init; } = 15;
    public int MeritSTR { get; init; } = 15;
    public int MeritDEX { get; init; } = 15;
    public int MeritVIT { get; init; } = 15;
    public int MeritAGI { get; init; } = 15;
    public int MeritINT { get; init; } = 15;
    public int MeritMND { get; init; } = 15;
    public int MeritCHR { get; init; } = 15;
    public int MeritCritRate { get; init; } = 5;

    public IReadOnlyDictionary<string, int>? GeneralMerits { get; init; }

    public IReadOnlyDictionary<string, int>? JobMerits { get; init; }

    public static BuildInputs From(PlayerState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return new(state.MasterLevel, state.JobPoints, state.MainJobLevel, state.SubJobLevel)
        {
            MeritHP = state.MeritHP, MeritMP = state.MeritMP,
            MeritSTR = state.MeritSTR, MeritDEX = state.MeritDEX, MeritVIT = state.MeritVIT, MeritAGI = state.MeritAGI,
            MeritINT = state.MeritINT, MeritMND = state.MeritMND, MeritCHR = state.MeritCHR, MeritCritRate = state.MeritCritRate,
            GeneralMerits = state.GeneralMerits,
            JobMerits = state.JobMeritsFor(state.MainJob),
        };
    }

    public static BuildInputs From(OptimizationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new(request.MasterLevel, request.JobPoints, request.MainJobLevel);
    }

    public bool Equals(BuildInputs? other) =>
        other is not null
        && MasterLevel == other.MasterLevel && JobPoints == other.JobPoints
        && MainJobLevel == other.MainJobLevel && SubJobLevel == other.SubJobLevel
        && MeritHP == other.MeritHP && MeritMP == other.MeritMP
        && MeritSTR == other.MeritSTR && MeritDEX == other.MeritDEX && MeritVIT == other.MeritVIT && MeritAGI == other.MeritAGI
        && MeritINT == other.MeritINT && MeritMND == other.MeritMND && MeritCHR == other.MeritCHR
        && MeritCritRate == other.MeritCritRate
        && SameLevels(GeneralMerits, other.GeneralMerits) && SameLevels(JobMerits, other.JobMerits);

    public override int GetHashCode()
    {
        var h = new HashCode();
        h.Add(MasterLevel); h.Add(JobPoints); h.Add(MainJobLevel); h.Add(SubJobLevel);
        h.Add(MeritHP); h.Add(MeritMP); h.Add(MeritSTR); h.Add(MeritDEX); h.Add(MeritVIT);
        h.Add(MeritAGI); h.Add(MeritINT); h.Add(MeritMND); h.Add(MeritCHR); h.Add(MeritCritRate);
        h.Add(GeneralMerits?.Count ?? -1); h.Add(JobMerits?.Count ?? -1);
        return h.ToHashCode();
    }

    private static bool SameLevels(IReadOnlyDictionary<string, int>? a, IReadOnlyDictionary<string, int>? b)
    {
        if (a is null || b is null) return a is null && b is null;
        return a.Count == b.Count && a.All(kv => b.TryGetValue(kv.Key, out var v) && v == kv.Value);
    }
}
