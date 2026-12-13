using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EduHub.Api.Tests.Support;

public static class Json
{
    /// <summary>Same enum rule as the API: "pending", not 0.</summary>
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<T>(Options))!;

    public static Task<HttpResponseMessage> PostJsonAsync(this HttpClient client, string url, object body)
        => client.PostAsJsonAsync(url, body, Options);
}
