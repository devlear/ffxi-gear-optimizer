using AwesomeAssertions;
using FFXIGearOptimizer.Core.Data.StaticData;
using FFXIGearOptimizer.Core.Engine;
using FFXIGearOptimizer.Engine.Buffs;

namespace FFXIGearOptimizer.Tests.EngineAdapter;

/// <summary>The engine host and mapping built over the real shipped GameData, shared by the adapter tests.</summary>
internal static class TestEngine
{
    private static readonly Lazy<EngineHost> LazyHost = new(() => new EngineHost(TestStaticData.Real()));

    public static EngineHost Host => LazyHost.Value;

    public static EngineMapping Mapping { get; } = new(LazyHost.Value);

    public static EngineCalculator Calculator { get; } = new(Mapping);
}

[Trait("Category", "Data")]
public class EngineHostTests
{
    [Fact]
    public void Data_IsBuiltOnce_FromTheShippedStore_WithEveryOptionalPart()
    {
        var host = new EngineHost(TestStaticData.Real());

        var data = host.Data;

        host.Data.Should().BeSameAs(data);
        data.Items.Items.Should().NotBeEmpty();
        data.Buffs.Should().NotBeNull();
        data.Resolver.Should().NotBeNull();
        data.ItemEffects.Should().NotBeNull();
        data.Spells.Should().NotBeNull();
        data.WeaponSkills.Should().NotBeNull();
    }

    [Fact]
    public async Task Data_BeforeTheStoreLoads_Throws_AndWorksOnceItHas()
    {
        var store = new StaticDataStore();
        var host = new EngineHost(store);

        host.Invoking(h => h.Data).Should().Throw<InvalidOperationException>();

        await store.EnsureLoadedAsync(new FileStaticDataSource(Path.Combine(AppContext.BaseDirectory, "GameData")));
        host.Data.WeaponSkills.Should().NotBeNull();
    }

    [Fact]
    public void Build_UsesDataForTheGearSet_AndEngineForTheRebuiltSet()
    {
        // A store holding only the gear set fails on the first rebuilt file, named by the engine's message.
        var real = TestStaticData.Real();
        var gearOnly = StaticDataManifest.Files.Where(f => f.Path.StartsWith(EngineHost.GearPrefix, StringComparison.Ordinal))
            .ToDictionary(f => f.Path, f => real.GetText(f.Path));

        var act = () => EngineHost.Build(StaticDataStore.FromDictionary(gearOnly));

        act.Should().Throw<FileNotFoundException>().WithMessage("*rebuilt*ranged_skill_types.json*");
    }

    [Fact]
    public void SongPlusMax_AndFoods_ComeFromBuffsJson()
    {
        TestEngine.Host.SongPlusMax(SongId.HonorMarch).Should().Be(4);
        TestEngine.Host.SongPlusMax(SongId.ValorMinuetV).Should().Be(8);
        TestEngine.Host.IsKnownFood("Grape Daifuku").Should().BeTrue();
        TestEngine.Host.IsKnownFood("Not A Food").Should().BeFalse();
    }
}
