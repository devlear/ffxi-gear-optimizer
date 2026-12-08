using AwesomeAssertions;
using FFXIGearOptimizer.Core.Repositories;
using Moq;

namespace FFXIGearOptimizer.Tests.Data;

public class CachedRepositoryDecoratorTests
{
    [Fact]
    public async Task GetAllAsync_should_cache_results()
    {
        // Arrange
        var innerRepository = new Mock<IRepository<IIdentifiable>>();
        var cachedRepository = new CachedRepositoryDecorator<IIdentifiable>(innerRepository.Object);
        // Act
        var firstCall = await cachedRepository.GetAllAsync();
        var secondCall = await cachedRepository.GetAllAsync();
        // Assert
        firstCall.Should().BeSameAs(secondCall);
        innerRepository.Invocations.Count.Should().Be(1);
    }
}
