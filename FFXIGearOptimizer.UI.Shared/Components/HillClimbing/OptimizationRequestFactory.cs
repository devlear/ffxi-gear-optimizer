using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.UI.Shared.Components.HillClimbing;

/// <summary>Builds the Hill Climb's <see cref="OptimizationRequest"/> from the Command Center state, for both optimizer panels.</summary>
public static class OptimizationRequestFactory
{
    public static OptimizationRequest Create(
        PlayerState player, OptimizerState optimizer, CharacterState character,
        List<OptimizationObjective> objectives, List<OptimizationConstraint> constraints,
        List<string> lockedSlots, List<string>? excludedItemNames,
        List<StatGoal>? goals = null, IReadOnlyDictionary<string, double>? statBase = null)
        => new(
            objectives, constraints, lockedSlots,
            player.MainJob, player.SubJob, player.MainJobLevel,
            player.MasterLevel, player.JobPoints,
            player.Equipment.ToDictionary(k => k.Key, v => v.Value.EquippedItem),
            optimizer.SelectedWeaponSkill, optimizer.SelectedTpLevel, optimizer.SelectedEnemyId,
            excludedItemNames,
            string.IsNullOrEmpty(optimizer.SelectedSpell) ? null : optimizer.SelectedSpell,
            optimizer.MagicBurst,
            character.CurrentAvailability,
            BuildInputs.From(player),
            goals, statBase);
}
