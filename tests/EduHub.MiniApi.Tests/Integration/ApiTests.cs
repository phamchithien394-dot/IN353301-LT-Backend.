using System.Net;
using System.Net.Http.Json;
using EduHub.MiniApi.Tests.Support;

namespace EduHub.MiniApi.Tests.Integration;

/// <summary>3.2: integration tests through HTTP with ApiFactory (no real PostgreSQL or Redis).</summary>
public class ApiTests
{
    [Fact]
    public async Task GetCourses_GoiHaiLan_LanDauMissLanSauHitVaChiTruyVanDbMotLan()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var first = await client.GetAsync("/api/v1/courses");
        var second = await client.GetAsync("/api/v1/courses");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal("MISS", Assert.Single(first.Headers.GetValues("X-Cache")));
        Assert.Equal("HIT", Assert.Single(second.Headers.GetValues("X-Cache")));
        Assert.Equal(1, factory.Repository.CoursesQueryCount);

        var courses = await second.Content.ReadFromJsonAsync<List<CourseDto>>();
        Assert.NotNull(courses);
        Assert.Equal(4, courses.Count);
    }

    [Fact]
    public async Task PostRegistration_ThanhCong_XoaCacheVaLanGetTiepTheoLaMiss()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        // Warm up cache
        var get1 = await client.GetAsync("/api/v1/courses");
        var get2 = await client.GetAsync("/api/v1/courses");
        Assert.Equal("MISS", Assert.Single(get1.Headers.GetValues("X-Cache")));
        Assert.Equal("HIT", Assert.Single(get2.Headers.GetValues("X-Cache")));
        Assert.Equal(1, factory.Repository.CoursesQueryCount);

        // Write: register member 5 for course 4 (which initially has 0 registrations)
        var post = await client.PostAsJsonAsync("/api/v1/courses/4/registrations", new CreateRegistrationRequest(5));
        Assert.Equal(HttpStatusCode.Created, post.StatusCode);

        // Cache should be invalidated -> next GET is MISS with updated seat count
        var get3 = await client.GetAsync("/api/v1/courses");
        Assert.Equal(HttpStatusCode.OK, get3.StatusCode);
        Assert.Equal("MISS", Assert.Single(get3.Headers.GetValues("X-Cache")));
        Assert.Equal(2, factory.Repository.CoursesQueryCount);

        var courses = await get3.Content.ReadFromJsonAsync<List<CourseDto>>();
        Assert.NotNull(courses);
        var course4 = Assert.Single(courses, c => c.Id == 4);
        Assert.Equal(1, course4.Registered);
    }

    [Fact]
    public async Task PatchRegistration_ThanhCong_XoaCacheVaLanGetTiepTheoLaMiss()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        // Warm up cache
        await client.GetAsync("/api/v1/courses");
        var hit = await client.GetAsync("/api/v1/courses");
        Assert.Equal("HIT", Assert.Single(hit.Headers.GetValues("X-Cache")));
        Assert.Equal(1, factory.Repository.CoursesQueryCount);

        // Cancel registration #2 (member 1, course 2, initially pending)
        var patch = await client.PatchAsJsonAsync("/api/v1/registrations/2", new UpdateStatusRequest("cancelled"));
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);

        // Next GET must be MISS and reflect updated active count for course 2 (2 -> 1)
        var afterPatch = await client.GetAsync("/api/v1/courses");
        Assert.Equal("MISS", Assert.Single(afterPatch.Headers.GetValues("X-Cache")));
        Assert.Equal(2, factory.Repository.CoursesQueryCount);

        var courses = await afterPatch.Content.ReadFromJsonAsync<List<CourseDto>>();
        Assert.NotNull(courses);
        var course2 = Assert.Single(courses, c => c.Id == 2);
        Assert.Equal(1, course2.Registered);
    }

    [Fact]
    public async Task CorsPreflight_OriginDuocPhep_TraAccessControlAllowOrigin()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/v1/courses");
        request.Headers.Add("Origin", "http://localhost:5173");
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "Content-Type");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values));
        Assert.Equal("http://localhost:5173", Assert.Single(values));
    }

    [Fact]
    public async Task CorsPreflight_OriginLa_KhongTraAccessControlAllowOrigin()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/v1/courses");
        request.Headers.Add("Origin", "https://evil.example.com");
        request.Headers.Add("Access-Control-Request-Method", "POST");

        var response = await client.SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task PostRegistration_VuotRateLimit_Tra429VoiProblemDetails()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        // Policy "writes" allows 5 requests per 60s
        for (var i = 0; i < 5; i++)
        {
            var resp = await client.PostAsJsonAsync("/api/v1/courses/4/registrations", new CreateRegistrationRequest(0));
            Assert.NotEqual(HttpStatusCode.TooManyRequests, resp.StatusCode);
        }

        // 6th write request within the same window must be rejected with 429 Problem Details
        var limited = await client.PostAsJsonAsync("/api/v1/courses/4/registrations", new CreateRegistrationRequest(0));

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal("application/problem+json", limited.Content.Headers.ContentType?.MediaType);
        Assert.True(limited.Headers.Contains("Retry-After"));
    }

    [Fact]
    public async Task GetCourses_KhongBiGioiHanBoiRateLimitWrites()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        for (var i = 0; i < 8; i++)
        {
            var response = await client.GetAsync("/api/v1/courses");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }
}
