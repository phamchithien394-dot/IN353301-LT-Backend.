using System.Text;
using System.Text.Json;
using EduHub.MiniApi.Caching;
using EduHub.MiniApi.Data;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Moq;

namespace EduHub.MiniApi.Tests.Unit;

/// <summary>Unit tests for CourseService cache-aside and Redis fallback using Moq.</summary>
public class CourseServiceTests
{
    private static readonly IReadOnlyList<CourseDto> SampleCourses =
    [
        new(1, "Lập trình Web", 40, 3),
        new(2, "Cơ sở dữ liệu", 35, 2),
    ];

    [Fact]
    public async Task GetCoursesAsync_CacheHit_KhongGoiRepositoryVaTraFromCacheTrue()
    {
        // Arrange
        var repo = new Mock<IEduHubRepository>(MockBehavior.Strict);
        var cache = new Mock<IDistributedCache>();
        var logger = new Mock<ILogger<CourseService>>();

        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(SampleCourses));
        cache.Setup(c => c.GetAsync(CourseService.ListKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(bytes);

        var service = new CourseService(repo.Object, cache.Object, logger.Object);

        // Act
        var result = await service.GetCoursesAsync();

        // Assert
        Assert.True(result.FromCache);
        Assert.Equal(SampleCourses.Count, result.Courses.Count);
        Assert.Equal("Lập trình Web", result.Courses[0].Title);
        repo.Verify(r => r.GetCoursesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetCoursesAsync_CacheMiss_DocDbGhiCacheVoiTtlVaTraFromCacheFalse()
    {
        // Arrange
        var repo = new Mock<IEduHubRepository>();
        var cache = new Mock<IDistributedCache>();
        var logger = new Mock<ILogger<CourseService>>();

        cache.Setup(c => c.GetAsync(CourseService.ListKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync((byte[]?)null);
        repo.Setup(r => r.GetCoursesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(SampleCourses);

        DistributedCacheEntryOptions? capturedOptions = null;
        cache.Setup(c => c.SetAsync(
                CourseService.ListKey,
                It.IsAny<byte[]>(),
                It.IsAny<DistributedCacheEntryOptions>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, byte[], DistributedCacheEntryOptions, CancellationToken>((_, _, opt, _) => capturedOptions = opt)
            .Returns(Task.CompletedTask);

        var service = new CourseService(repo.Object, cache.Object, logger.Object);

        // Act
        var result = await service.GetCoursesAsync();

        // Assert
        Assert.False(result.FromCache);
        Assert.Equal(SampleCourses.Count, result.Courses.Count);
        repo.Verify(r => r.GetCoursesAsync(It.IsAny<CancellationToken>()), Times.Once);
        cache.Verify(c => c.SetAsync(
            CourseService.ListKey,
            It.IsAny<byte[]>(),
            It.IsAny<DistributedCacheEntryOptions>(),
            It.IsAny<CancellationToken>()), Times.Once);
        Assert.NotNull(capturedOptions);
        Assert.Equal(CourseService.CacheTtl, capturedOptions.AbsoluteExpirationRelativeToNow);
    }

    [Fact]
    public async Task GetCoursesAsync_RedisLoiKhiDoc_FallbackVeDbVaKhongGhiLaiCache()
    {
        // Arrange
        var repo = new Mock<IEduHubRepository>();
        var cache = new Mock<IDistributedCache>();
        var logger = new Mock<ILogger<CourseService>>();

        cache.Setup(c => c.GetAsync(CourseService.ListKey, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Redis connection failed"));
        repo.Setup(r => r.GetCoursesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(SampleCourses);

        var service = new CourseService(repo.Object, cache.Object, logger.Object);

        // Act
        var result = await service.GetCoursesAsync();

        // Assert
        Assert.False(result.FromCache);
        Assert.Equal(SampleCourses.Count, result.Courses.Count);
        repo.Verify(r => r.GetCoursesAsync(It.IsAny<CancellationToken>()), Times.Once);
        cache.Verify(c => c.SetAsync(
            It.IsAny<string>(),
            It.IsAny<byte[]>(),
            It.IsAny<DistributedCacheEntryOptions>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task InvalidateAsync_XoaKeyTrongCache()
    {
        // Arrange
        var repo = new Mock<IEduHubRepository>();
        var cache = new Mock<IDistributedCache>();
        var logger = new Mock<ILogger<CourseService>>();

        var service = new CourseService(repo.Object, cache.Object, logger.Object);

        // Act
        await service.InvalidateAsync();

        // Assert
        cache.Verify(c => c.RemoveAsync(CourseService.ListKey, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task InvalidateAsync_RedisLoi_KhongNemNgoaiLe()
    {
        // Arrange
        var repo = new Mock<IEduHubRepository>();
        var cache = new Mock<IDistributedCache>();
        var logger = new Mock<ILogger<CourseService>>();

        cache.Setup(c => c.RemoveAsync(CourseService.ListKey, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TimeoutException("Redis timed out"));

        var service = new CourseService(repo.Object, cache.Object, logger.Object);

        // Act & Assert
        var exception = await Record.ExceptionAsync(() => service.InvalidateAsync());
        Assert.Null(exception);
    }
}
