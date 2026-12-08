using FFXIGearOptimizer.Core.Combat.Models;
using FFXIGearOptimizer.Core.Enemies.Models;
using FFXIGearOptimizer.Core.Models;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Spells.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;

/// <summary>
/// The fixed inputs of one hill-climb run: everything an evaluator needs besides the current set and the batch.
/// <paramref name="Candidates"/> holds each unlocked slot's narrowed candidate list, in search order (the empty choice
/// included as null); the ammo and sub follow-ups of a ranged or main candidate pick from it.
/// <paramref name="Spell"/> is the spell the "Spell Damage" objective casts (null: none) and <paramref name="MagicBurst"/>
/// whether it is cast as a magic burst; both cross to the workers with the rest of the context.
/// </summary>
public sealed record HillClimbRunContext(
    OptimizationRequest Request, BuffState Buffs, DebuffState Debuffs,
    string MainJob, string SubJob, string? WsName, int Tp, EnemyDto? Enemy, bool HasDualWield,
    IReadOnlyDictionary<string, IReadOnlyList<GearItem?>> Candidates,
    Spell? Spell = null, bool MagicBurst = false);
