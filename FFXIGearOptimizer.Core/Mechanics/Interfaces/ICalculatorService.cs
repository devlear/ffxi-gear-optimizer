using FFXIGearOptimizer.Core.Mechanics.Models;
using System.Threading.Tasks;

namespace FFXIGearOptimizer.Core.Mechanics.Interfaces;

public interface ICalculatorService
{
    Task<TpCalculationResult> CalculateTpAsync(TpCalculationRequest request);
    Task<WsCalculationResult> CalculateWsAsync(WsCalculationRequest request);

    /// <summary>The spell's damage (engine spec 08) with the request's gear, buffs, storm and magic burst switch.</summary>
    Task<SpellCalculationResult> CalculateSpellAsync(SpellCalculationRequest request);
}
