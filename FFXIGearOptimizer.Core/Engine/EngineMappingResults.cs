using FFXIGearOptimizer.Engine;
using FFXIGearOptimizer.Engine.Buffs;
using FFXIGearOptimizer.Engine.Enemies;

namespace FFXIGearOptimizer.Core.Engine;

public sealed record EngineWarning(string Subject, string Message)
{
    public override string ToString() => $"{Subject}: {Message}";
}

public sealed record GearMapping(GearSet Gear, IReadOnlyList<GearSlot> EmptiedSlots, IReadOnlyList<EngineWarning> Warnings);

public sealed record BuffMapping(BuffSelection Selection, IReadOnlyList<EngineWarning> Warnings);

public sealed record DebuffMapping(DebuffSelection Selection, IReadOnlyList<EngineWarning> Warnings);

public sealed record BuildMapping(CharacterBuild? Build, string? Error)
{
    public bool Ok => Build is not null;

    public IReadOnlyList<EngineWarning> Warnings { get; init; } = [];

    public NinjutsuMeritExtra NinjutsuExtra { get; init; } = NinjutsuMeritExtra.None;
}

public sealed record NinjutsuMeritExtra(int MagicAccuracy, int MagicAttack)
{
    public static NinjutsuMeritExtra None { get; } = new(0, 0);
}
