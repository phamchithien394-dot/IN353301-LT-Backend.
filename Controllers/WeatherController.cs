using EduHub.Api.Weather;
using Microsoft.AspNetCore.Mvc;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace EduHub.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class WeatherController(WeatherClient client) : ControllerBase
{
    /// <summary>Current weather (default: Cao Lãnh). Calls the external weather API through the resilient typed client.</summary>
    [HttpGet]
    [ProducesResponseType<CurrentWeather>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout)]
    public async Task<IActionResult> Get(double lat = 10.46, double lon = 105.63, CancellationToken ct = default)
    {
        try
        {
            var weather = await client.GetCurrentAsync(lat, lon, ct);
            if (weather?.Current is null)
                return Problem(title: "Bad Gateway", detail: "The weather service returned an empty response.",
                    statusCode: StatusCodes.Status502BadGateway);
            return Ok(weather.Current);
        }
        catch (TimeoutRejectedException)
        {
            return Problem(title: "Gateway Timeout", detail: "The weather service did not answer in time.",
                statusCode: StatusCodes.Status504GatewayTimeout);
        }
        catch (BrokenCircuitException)
        {
            return Problem(title: "Service Unavailable", detail: "The weather service is temporarily unavailable (circuit open).",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
        catch (HttpRequestException ex)
        {
            return Problem(title: "Bad Gateway", detail: $"The weather service failed: {ex.Message}",
                statusCode: StatusCodes.Status502BadGateway);
        }
        catch (System.Text.Json.JsonException)
        {
            return Problem(title: "Bad Gateway", detail: "The weather service returned an unreadable response.",
                statusCode: StatusCodes.Status502BadGateway);
        }
    }
}
