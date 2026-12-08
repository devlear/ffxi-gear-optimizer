using AwesomeAssertions;
using FFXIGearOptimizer.Core.Repositories;
using Moq;

namespace FFXIGearOptimizer.Tests.Data;

public class IdentifiableRepositoryDecoratorTests
{
    [Fact]
    public async Task GetAllAsync_should_increment_ids()
    {
        // Arrange
        var items = new List<MockIdentifiable>
        {
            new MockIdentifiable { Name = "A" },
            new MockIdentifiable { Name = "B" },
            new MockIdentifiable { Name = "C" }
        };
        var innerRepository = new Mock<IRepository<MockIdentifiable>>();
        innerRepository.Setup(r => r.GetAllAsync()).ReturnsAsync(items);
        var repository = new IdentifiableRepositoryDecorator<MockIdentifiable>(innerRepository.Object);
        // Act
        var result = await repository.GetAllAsync();
        // Assert
        var resultList = result.ToList();
        resultList[0].Id.Should().Be(1);
        resultList[1].Id.Should().Be(2);
        resultList[2].Id.Should().Be(3);
    }
}
