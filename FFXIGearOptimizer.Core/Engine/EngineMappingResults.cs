using FFXIGearOptimizer.Engine;
using FFXIGearOptimizer.Engine.Buffs;
using FFXIGearOptimizer.Engine.Enemies;

namespace FFXIGearOptimizer.Core.Engine;

/// <summary>
/// Something the adapter could not carry over to the engine: <paramref name="Subject"/> is what the user picked (a slot and
/// item, a buff, a debuff), <paramref name="Message"/> says what happened to it. Shown to the user, never swallowed.
/// </summary>
public sealed record EngineWarning(string Subject, string Message)
{
    public override string ToString() => $"{Subject}: {Message}";
}

/// <summary>An app gear set as an engine <see cref="GearSet"/>. Slots in <see cref="EmptiedSlots"/> held an item the engine does not know.</summary>
public sealed record GearMapping(GearSet Gear, IReadOnlyList<GearSlot> EmptiedSlots, IReadOnlyList<EngineWarning> Warnings);

/// <summary>The player's buffs as a <see cref="BuffSelection"/>, with a warning for each pick the engine has no input for.</summary>
public sealed record BuffMapping(BuffSelection Selection, IReadOnlyList<EngineWarning> Warnings);

/// <summary>The target's debuffs as a <see cref="DebuffSelection"/>, with a warning for each pick the engine has no input for.</summary>
public sealed record DebuffMapping(DebuffSelection Selection, IReadOnlyList<EngineWarning> Warnings);

/// <summary>
/// The player's <see cref="CharacterBuild"/>, or the reason there is none (<see cref="Error"/>). <see cref="Warnings"/> name
/// inputs the engine cannot take as given (a main job below 99, a sub job below its master-level cap).
/// </summary>
public sealed record BuildMapping(CharacterBuild? Build, string? Error)
{
    public bool Ok => Build is not null;

    public IReadOnlyList<EngineWarning> Warnings { get; init; } = [];
}
