namespace EduHub.Api.FakeWeather;

/// <summary>
/// A local stand-in for Open-Meteo, mapped under /fake-weather in Development only. Tests and demos use it instead of
/// the real internet. Control it with: PUT /fake-weather/_control?mode=ok|error|flaky|slow|badjson[&amp;failures=2].
/// </summary>
public sealed class FakeWeatherState
{
    private readonly object _gate = new();
    public string Mode { get; private set; } = "ok";
    public int Calls { get; private set; }
    public string LastQuery { get; private set; } = "";
    private int _failuresLeft;

    public void Set(string mode, int failures)
    {
        lock (_gate) { Mode = mode; _failuresLeft = failures; Calls = 0; LastQuery = ""; }
    }

    /// <summary>Records one call and returns the mode that applies to it.</summary>
    public string NextCall(string query)
    {
        lock (_gate)
        {
            Calls++;
            LastQuery = query;
            if (Mode == "flaky")
            {
                if (_failuresLeft > 0) { _failuresLeft--; return "error"; }
                return "ok";
            }
            return Mode;
        }
    }

    public (string Mode, int Calls, string LastQuery) Snapshot() { lock (_gate) return (Mode, Calls, LastQuery); }
}

public static class FakeWeatherEndpoints
{
    private static readonly HashSet<string> Modes = ["ok", "error", "flaky", "slow", "badjson"];

    public static void MapFakeWeather(this WebApplication app)
    {
        var group = app.MapGroup("/fake-weather").ExcludeFromDescription();

        group.MapGet("/v1/forecast", async (HttpContext ctx, double? latitude, double? longitude, FakeWeatherState state) =>
        {
            switch (state.NextCall(ctx.Request.QueryString.Value ?? ""))
            {
                case "error":
                    return Results.StatusCode(StatusCodes.Status500InternalServerError);
                case "slow":
                    await Task.Delay(TimeSpan.FromSeconds(10), ctx.RequestAborted);   // stops when the caller gives up
                    break;
                case "badjson":
                    return Results.Content("{\"current\": ", "application/json");
            }

            // Same shape as Open-Meteo: {"current":{"time":...,"temperature_2m":...,"wind_speed_10m":...}}
            return Results.Json(new
            {
                latitude,
                longitude,
                current = new { time = "2026-11-04T01:00", temperature_2m = 28.4, wind_speed_10m = 11.4 },
            });
        });

        group.MapGet("/_control", (FakeWeatherState state) =>
        {
            var (mode, calls, lastQuery) = state.Snapshot();
            return Results.Ok(new { mode, calls, lastQuery });
        });

        group.MapPut("/_control", (string mode, int? failures, FakeWeatherState state) =>
        {
            if (!Modes.Contains(mode)) return Results.BadRequest(new { error = "mode must be one of: " + string.Join(", ", Modes) });
            state.Set(mode, failures ?? 2);
            return Results.Ok(new { mode, failures = failures ?? 2 });
        });
    }
}
