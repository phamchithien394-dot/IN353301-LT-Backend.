using Microsoft.Extensions.Caching.Distributed;

namespace EduHub.Api.Diagnostics;

public static class DiagnosticsEndpoints
{
    /// <summary>Development-only helper endpoint used by scripts/smoke.sh. Never map it in production.</summary>
    public static void MapDiagnostics(this WebApplication app)
    {
        app.MapGet("/api/diagnostics/cache", (SqlCommandCounter sql, IDistributedCache distributed) => Results.Ok(new
        {
            sqlCommands = sql.Count,
            // "RedisCache" once T2 is done; "MemoryDistributedCache" is the in-process fallback.
            distributedCache = distributed.GetType().Name,
        })).ExcludeFromDescription();
    }
}
