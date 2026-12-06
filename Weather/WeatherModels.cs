using System.Text.Json.Serialization;

namespace EduHub.Api.Weather;

// Shape of the Open-Meteo "current" response (the local fake returns the same shape).
public record WeatherResponse(
    [property: JsonPropertyName("current")] CurrentWeather Current);

public record CurrentWeather(
    [property: JsonPropertyName("time")] string Time,
    [property: JsonPropertyName("temperature_2m")] double Temperature,
    [property: JsonPropertyName("wind_speed_10m")] double WindSpeed);
