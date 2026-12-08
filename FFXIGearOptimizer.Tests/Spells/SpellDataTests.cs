using AwesomeAssertions;
using FFXIGearOptimizer.Core.Repositories;
using FFXIGearOptimizer.Core.Spells.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FFXIGearOptimizer.Tests.Spells;

/// <summary>
/// spells.json through the real configuration: the damage spells the engine casts and the Windower spells with their cast
/// times, recasts and skills. Note: the repository stack wraps everything in ErrorReportingRepositoryDecorator, which turns a
/// JSON error (e.g. a bad enum string) into an EMPTY list. If the count test reports 0, deserialise spells.json by hand to see
/// the real exception.
/// </summary>
public class SpellDataTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public SpellDataTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private async Task<List<Spell>> LoadSpellsAsync()
    {
        var repo = _factory.Services.GetRequiredService<IRepository<Spell>>();
        return (await repo.GetAllAsync()).ToList();
    }

    [Fact]
    public async Task SpellRepository_LoadsTheDamageSpells_AndTheWindowerSpells_ThroughTheRealConfiguration()
    {
        var spells = await LoadSpellsAsync();

        spells.Count(s => s.Type == SpellType.ElementalMagic).Should().Be(52);
        spells.Count(s => s.Type == SpellType.Ninjutsu).Should().Be(18);
        spells.Count(s => s.Type == SpellType.QuickDraw).Should().Be(6);
        spells.Count(s => s.Type == SpellType.Other).Should().Be(704, "every learnable Windower spell except Trusts and avatar pacts");
    }

    // Windower resources (resources_data/spells.lua): base casting time and recast in seconds, skill and type.
    [Theory]
    [InlineData("Cure IV", 2.5, 8, "Healing Magic", "WhiteMagic")]
    [InlineData("Utsusemi: Ni", 1.5, 45, "Ninjutsu", "Ninjutsu")]
    [InlineData("Mage's Ballad III", 8, 24, "Singing", "BardSong")]
    [InlineData("Haste II", 3, 20, "Enhancing Magic", "WhiteMagic")]
    [InlineData("Stone VI", 10.5, 60, "Elemental Magic", "BlackMagic")]
    public async Task Spells_CarryWindowerCastTimeRecastAndSkill(string name, double castTime, double recast, string skill, string magic)
    {
        var spell = (await LoadSpellsAsync()).Single(s => s.Name == name);

        spell.CastTime.Should().Be(castTime);
        spell.Recast.Should().Be(recast);
        spell.Skill.Should().Be(skill);
        spell.Magic.Should().Be(magic);
    }

    [Fact]
    public async Task EverySpellButQuickDraw_HasACastTimeAndRecast()
    {
        var spells = await LoadSpellsAsync();

        spells.Where(s => s.Type != SpellType.QuickDraw).Should().OnlyContain(s => s.CastTime != null && s.Recast != null);
    }

    [Fact]
    public async Task SpellNames_AreUnique()
    {
        var spells = await LoadSpellsAsync();

        spells.Select(s => s.Name).Should().OnlyHaveUniqueItems();
    }
}
