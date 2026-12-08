using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Core.Mechanics.Interfaces;
using FFXIGearOptimizer.Core.Mechanics.Models;
using FFXIGearOptimizer.Core.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FFXIGearOptimizer.Core.Mechanics.Services;

/// <summary>
/// The calculator's weapon skill, spell and TP figures, computed by the engine (<see cref="EngineCalculator"/>). A result the
/// engine cannot give comes back with its status and reason instead of a 0, and every result lists the warnings of its inputs.
/// </summary>
public class CalculatorService : ICalculatorService
{
    private readonly EngineCalculator _engine;

    public CalculatorService(EngineCalculator engine)
    {
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
    }

    private static IEnumerable<KeyValuePair<string, GearItem?>> Gear(Dictionary<string, GearItem> equipment) =>
        equipment.Select(kv => new KeyValuePair<string, GearItem?>(kv.Key, kv.Value));

    public Task<TpCalculationResult> CalculateTpAsync(TpCalculationRequest request)
    {
        var setup = _engine.CreateSetup(request.MainJob, request.SubJob, request.Buffs, request.Build);
        return Task.FromResult(_engine.ComputeTp(setup, Gear(request.Equipment)));
    }

    public Task<WsCalculationResult> CalculateWsAsync(WsCalculationRequest request)
    {
        var setup = _engine.CreateSetup(request.MainJob, request.SubJob, request.Buffs, request.Build);
        var enemy = EngineCalculator.CreateEnemy(request.Enemy, request.Debuffs, request.Buffs);
        return Task.FromResult(_engine.ComputeWs(setup, enemy, request.WsName, request.Tp, Gear(request.Equipment)));
    }

    public Task<SpellCalculationResult> CalculateSpellAsync(SpellCalculationRequest request)
    {
        var setup = _engine.CreateSetup(request.MainJob, request.SubJob, request.Buffs, request.Build);
        var enemy = EngineCalculator.CreateEnemy(request.Enemy, request.Debuffs, request.Buffs);
        return Task.FromResult(_engine.ComputeSpell(setup, enemy, request.Spell, request.MagicBurst, Gear(request.Equipment)));
    }
}
