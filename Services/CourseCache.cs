using System.Text.Json;
using EduHub.Api.Dtos;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;

namespace EduHub.Api.Services;

/// <summary>
/// Cache for course reads (see ICourseCache). T1: IMemoryCache for details; T2: IDistributedCache (Redis) for lists.
/// </summary>
public sealed class CourseCache : ICourseCache
{
    // Lists are cached under "courses:list:v<version>:<search>:<page>:<size>"; changing the version in Redis abandons
    // all old lists at once (they expire by TTL). This is how many keys are invalidated without scanning for them.
    private const string VersionKey = "courses:list:version";

    private readonly IMemoryCache _memory;
    private readonly IDistributedCache _distributed;
    private readonly ILogger<CourseCache> _logger;

    public CourseCache(IMemoryCache memory, IDistributedCache distributed, ILogger<CourseCache> logger)
    {
        _memory = memory;
        _distributed = distributed;
        _logger = logger;
    }

    private static string DetailKey(int id) => $"course:{id}";

    // ---- ch3b-T1: IMemoryCache, cache-aside ----

    public async Task<CourseDetailDto?> GetOrLoadDetailAsync(int id, Func<Task<CourseDetailDto?>> load)
    {
        var key = DetailKey(id);
        if (_memory.TryGetValue(key, out CourseDetailDto? cached) && cached is not null)
            return cached;                                    // hit: no SQL

        var loaded = await load();
        if (loaded is not null)                               // never cache "not found"
            _memory.Set(key, loaded, new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5),
                SlidingExpiration = TimeSpan.FromMinutes(1),
            });
        return loaded;
    }

    public void RemoveDetail(int id) => _memory.Remove(DetailKey(id));

    // ---- ch3b-T2: IDistributedCache (Redis), cache-aside with a version key ----

    public async Task<IReadOnlyList<CourseDetailDto>> GetOrLoadListAsync(
        string? search, int page, int size, Func<Task<IReadOnlyList<CourseDetailDto>>> load)
    {
        var term = Uri.EscapeDataString((search ?? "").Trim().ToLowerInvariant());
        if (term.Length > 100) return await load();

        string key;
        try
        {
            var version = await _distributed.GetStringAsync(VersionKey) ?? "0";
            key = $"courses:list:v{version}:{term}:{page}:{size}";
            var json = await _distributed.GetStringAsync(key);
            if (json is not null)
            {
                var hit = JsonSerializer.Deserialize<List<CourseDetailDto>>(json);
                if (hit is not null) return hit;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Distributed cache unavailable while reading course list; falling back to the database.");
            return await load();
        }

        var list = await load();
        try
        {
            await _distributed.SetStringAsync(key, JsonSerializer.Serialize(list), new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2),
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not write course list to the distributed cache.");
        }
        return list;
    }

    public async Task InvalidateListsAsync()
    {
        try
        {
            await _distributed.SetStringAsync(VersionKey, Guid.NewGuid().ToString("N"), new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(1),
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not invalidate course lists in the distributed cache.");
        }
    }
}
