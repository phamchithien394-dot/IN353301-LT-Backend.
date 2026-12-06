using Microsoft.AspNetCore.Identity;

namespace EduHub.Api.Data;

/// <summary>Login account (ASP.NET Core Identity). Separate from <c>Member</c>, which is an enrolment record.</summary>
public class ApplicationUser : IdentityUser
{
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
}
