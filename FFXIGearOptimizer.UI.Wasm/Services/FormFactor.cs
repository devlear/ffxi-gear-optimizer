using FFXIGearOptimizer.UI.Shared.Services;

namespace FFXIGearOptimizer.UI.Wasm.Services;

public class FormFactor : IFormFactor
{
    public string GetFormFactor() => "Web";

    public string GetPlatform() => "Browser";
}
