using System.Net;
using System.Net.Http.Json;
using EduHub.Api.Dtos;
using EduHub.Api.Tests.Support;

namespace EduHub.Api.Tests.Integration;

// ch3c-T4: integration tests for registrations. Each test creates its own course and members,
// so the tests do not depend on each other or on the order they run in.
public class RegistrationsApiTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;
    public RegistrationsApiTests(ApiFactory factory) => _client = factory.CreateClient();

    private async Task<int> NewCourseAsync(int capacity)
    {
        var response = await _client.PostJsonAsync("/api/courses",
            new { title = $"Course {Guid.NewGuid():N}", capacity, fee = 0 });
        return (await response.ReadAsync<CourseDto>()).Id;
    }

    private async Task<int> NewMemberAsync()
    {
        var response = await _client.PostJsonAsync("/api/members",
            new { fullName = "Member", email = $"m.{Guid.NewGuid():N}@dthu.edu.vn" });
        return (await response.ReadAsync<MemberDto>()).Id;
    }

    [Fact]
    public async Task Register_Returns201_WithPendingStatus()
    {
        var course = await NewCourseAsync(5);
        var member = await NewMemberAsync();

        var response = await _client.PostJsonAsync($"/api/courses/{course}/registrations", new { memberId = member });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var dto = await response.ReadAsync<RegistrationDto>();
        Assert.Equal(EduHub.Api.Domain.RegistrationStatus.Pending, dto.Status);
    }

    [Fact]
    public async Task Register_Twice_Returns409()
    {
        var course = await NewCourseAsync(5);
        var member = await NewMemberAsync();
        var first = await _client.PostJsonAsync($"/api/courses/{course}/registrations", new { memberId = member });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await _client.PostJsonAsync($"/api/courses/{course}/registrations", new { memberId = member });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Register_WhenCourseIsFull_Returns409()
    {
        var course = await NewCourseAsync(1);
        var member1 = await NewMemberAsync();
        var member2 = await NewMemberAsync();
        var first = await _client.PostJsonAsync($"/api/courses/{course}/registrations", new { memberId = member1 });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await _client.PostJsonAsync($"/api/courses/{course}/registrations", new { memberId = member2 });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Register_MissingCourseOrMember_Returns404()
    {
        var course = await NewCourseAsync(5);
        var member = await NewMemberAsync();

        var missingCourse = await _client.PostJsonAsync("/api/courses/999999/registrations", new { memberId = member });
        var missingMember = await _client.PostJsonAsync($"/api/courses/{course}/registrations", new { memberId = 999999 });

        Assert.Equal(HttpStatusCode.NotFound, missingCourse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingMember.StatusCode);
    }

    [Fact]
    public async Task Register_MemberIdZero_Returns400()
    {
        var course = await NewCourseAsync(5);

        var response = await _client.PostJsonAsync($"/api/courses/{course}/registrations", new { memberId = 0 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Patch_ConfirmThenCancel_Returns200_ThenConfirmAgainReturns409()
    {
        var course = await NewCourseAsync(5);
        var member = await NewMemberAsync();
        var create = await _client.PostJsonAsync($"/api/courses/{course}/registrations", new { memberId = member });
        var reg = await create.ReadAsync<RegistrationDto>();

        var confirm = await _client.PatchAsJsonAsync($"/api/registrations/{reg.Id}", new { status = "confirmed" });
        var cancel = await _client.PatchAsJsonAsync($"/api/registrations/{reg.Id}", new { status = "cancelled" });
        var confirmAgain = await _client.PatchAsJsonAsync($"/api/registrations/{reg.Id}", new { status = "confirmed" });

        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        Assert.Equal(EduHub.Api.Domain.RegistrationStatus.Confirmed, (await confirm.ReadAsync<RegistrationDto>()).Status);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        Assert.Equal(EduHub.Api.Domain.RegistrationStatus.Cancelled, (await cancel.ReadAsync<RegistrationDto>()).Status);
        Assert.Equal(HttpStatusCode.Conflict, confirmAgain.StatusCode);
    }

    [Fact]
    public async Task ListByCourse_FiltersByStatus()
    {
        var course = await NewCourseAsync(5);
        var member1 = await NewMemberAsync();
        var member2 = await NewMemberAsync();
        var reg1 = await (await _client.PostJsonAsync($"/api/courses/{course}/registrations", new { memberId = member1 }))
            .ReadAsync<RegistrationDto>();
        await _client.PostJsonAsync($"/api/courses/{course}/registrations", new { memberId = member2 });
        await _client.PatchAsJsonAsync($"/api/registrations/{reg1.Id}", new { status = "confirmed" });

        var response = await _client.GetAsync($"/api/courses/{course}/registrations?status=confirmed");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = await response.ReadAsync<List<RegistrationDto>>();
        var only = Assert.Single(list);
        Assert.Equal(reg1.Id, only.Id);
        Assert.Equal(EduHub.Api.Domain.RegistrationStatus.Confirmed, only.Status);
    }
}
