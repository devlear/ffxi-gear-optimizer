using AwesomeAssertions;
using FFXIGearOptimizer.Engine;

namespace FFXIGearOptimizer.Engine.Tests;

public class SmokeTests
{
    [Fact]
    public void EngineAssemblyLoads()
    {
        typeof(EngineInfo).Assembly.GetName().Name.Should().Be("FFXIGearOptimizer.Engine");
    }
}
