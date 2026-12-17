using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Builder;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.PlayerConfig;

namespace FFXIGearOptimizer.UI.Shared.Services;

public static class OptimizationRequestFactory
{
    public static OptimizationRequest Create(
        PlayerState player, OptimizerState optimizer, CharacterState character,
        List<string> lockedSlots, List<string>? excludedItemNames,
        List<StatGoal>? goals = null, IReadOnlyDictionary<string, double>? statBase = null,
        List<string>? includedItemNames = null, List<CustomGearEntry>? customItems = null)
        => new(
            [], lockedSlots,
            player.MainJob, player.SubJob, player.MainJobLevel,
            player.MasterLevel, player.JobPoints,
            player.Equipment.ToDictionary(k => k.Key, v => v.Value.EquippedItem),
            optimizer.SelectedWeaponSkill, optimizer.SelectedTpLevel, optimizer.SelectedEnemyId,
            excludedItemNames,
            string.IsNullOrEmpty(optimizer.SelectedSpell) ? null : optimizer.SelectedSpell,
            optimizer.MagicBurst,
            character.CurrentAvailability,
            BuildInputs.From(player),
            goals, statBase, includedItemNames, customItems);
}
