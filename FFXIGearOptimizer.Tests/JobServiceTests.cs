using FFXIGearOptimizer.Core.Jobs.Services;
using FFXIGearOptimizer.Core.Jobs.Models;
using AwesomeAssertions;
using Xunit;

namespace FFXIGearOptimizer.Tests;

public class JobServiceTests
{
    [Fact]
    public async Task SkillService_ReturnsSkillsForWarrior()
    {
        // Arrange
        // Literal copy of the job_skills.json entry this test reads.
        var service = new SkillService(TestStaticData.JobData(skills: """{"war": {"Great Axe Skill": 424}}"""));

        // Act
        var skills = await service.GetJobSkillsAsync("war");

        // Assert
        skills.Should().NotBeEmpty();
        skills.Should().Contain(s => s.Name == "Great Axe Skill");
        var greatAxe = skills.First(s => s.Name == "Great Axe Skill");
        greatAxe.Value.Should().Be(424);
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task GiftService_ReturnsGifts()
    {
        // Arrange
        var service = new GiftService(TestStaticData.Real());

        // Act
        var gifts = await service.GetGiftsAsync();

        // Assert
        gifts.Should().NotBeEmpty();
        gifts.Should().Contain(g => g.Description.Contains("Su1"));
    }

    [Fact]
    [Trait("Category", "Data")]
    public async Task GiftService_ReturnsActiveGiftsFor2100JP()
    {
        // Arrange
        var service = new GiftService(TestStaticData.Real());

        // Act
        var activeGifts = await service.GetActiveGiftsAsync(2100);

        // Assert
        activeGifts.Should().HaveCount(24);
        activeGifts.Should().Contain(g => g.Description.Contains("Su5"));
    }
}
