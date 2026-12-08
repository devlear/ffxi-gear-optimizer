using AwesomeAssertions;
using FFXIGearOptimizer.Core.Repositories;
using Microsoft.Extensions.Logging;
using Moq;

namespace FFXIGearOptimizer.Tests.Data;

public class ErrorReportingRepositoryDecoratorTests
{
    [Fact]
    public async Task GetAllAsync_should_log_error_and_return_empty_list_on_exception()
    {
        // Arrange
        var innerRepository = new Mock<IRepository<object>>();
        var logger = new Mock<ILogger<ErrorReportingRepositoryDecorator<object>>>();
        var repository = new ErrorReportingRepositoryDecorator<object>(innerRepository.Object, logger.Object);
        innerRepository.Setup(r => r.GetAllAsync()).ThrowsAsync(new Exception("Test exception"));
        // Act
        var result = await repository.GetAllAsync();
        // Assert
        logger.Verify(
            x => x.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
        result.Should().BeEmpty();
    }
}
