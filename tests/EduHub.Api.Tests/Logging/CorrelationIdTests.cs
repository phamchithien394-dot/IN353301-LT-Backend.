using System.Net.Http.Json;
using System.Text.RegularExpressions;
using EduHub.Api.Tests.Support;

namespace EduHub.Api.Tests.Logging;

// ch3c-T2 (part 1): the correlation id middleware.
public class CorrelationIdTests : IClassFixture<ApiFactory>
{
    private const string Header = "X-Correlation-Id";
    private readonly ApiFactory _factory;
    public CorrelationIdTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public async Task NoHeader_ResponseGetsAGeneratedId()
    {
        var response = await _factory.CreateClient().GetAsync("/api/courses");

        var id = Assert.Single(response.Headers.GetValues(Header));
        Assert.Matches(new Regex("^[0-9a-f]{32}$"), id);   // Guid.ToString("N")
    }

    [Fact]
    public async Task HeaderSent_IsEchoedBack()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/courses");
        request.Headers.Add(Header, "abc-123");

        var response = await _factory.CreateClient().SendAsync(request);

        Assert.Equal("abc-123", Assert.Single(response.Headers.GetValues(Header)));
    }

    [Theory]
    [InlineData("has space")]
    [InlineData("line\\nbreak")]
    [InlineData("<script>alert(1)</script>")]
    public async Task UnsafeHeader_IsReplacedByAGeneratedId(string bad)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/courses");
        request.Headers.TryAddWithoutValidation(Header, bad);

        var response = await _factory.CreateClient().SendAsync(request);

        var id = Assert.Single(response.Headers.GetValues(Header));
        Assert.NotEqual(bad, id);
        Assert.Matches(new Regex("^[0-9a-f]{32}$"), id);
    }

    [Fact]
    public async Task TooLongHeader_IsReplacedByAGeneratedId()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/courses");
        request.Headers.Add(Header, new string('a', 65));

        var response = await _factory.CreateClient().SendAsync(request);

        Assert.Equal(32, Assert.Single(response.Headers.GetValues(Header)).Length);
    }

    [Fact]
    public async Task EveryLogEventOfARequest_CarriesTheId()
    {
        await _factory.SeedAsync();
        var client = _factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/courses/4/registrations")
        {
            Content = JsonContent.Create(new { memberId = 5 }),
        };
        request.Headers.Add(Header, "trace-42");

        var response = await client.SendAsync(request);
        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);

        await _factory.Logs.WaitForAsync(e => CapturingSink.Prop(e, "CorrelationId") == "trace-42"
                                              && e.MessageTemplate.Text.StartsWith("HTTP"));
        var mine = _factory.Logs.Events.Where(e => CapturingSink.Prop(e, "CorrelationId") == "trace-42").ToList();
        // The service line ("Member {MemberId} registered ...") and the request summary line both have the id.
        Assert.Contains(mine, e => e.MessageTemplate.Text.Contains("registered for course"));
        Assert.Contains(mine, e => e.MessageTemplate.Text.StartsWith("HTTP"));
    }
}
