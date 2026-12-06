namespace EduHub.Api.Security;

/// <summary>Names of the authorization policies. Registered in Program.cs, used in [Authorize(Policy = ...)].</summary>
public static class AuthPolicies
{
    /// <summary>The caller must be in the Admin role.</summary>
    public const string AdminOnly = "AdminOnly";

    /// <summary>The caller's token must carry the claim Permission = courses.delete.</summary>
    public const string CanDeleteCourses = "CanDeleteCourses";

    /// <summary>Name of the CORS policy for the front-end (IN4529, Vite dev server).</summary>
    public const string CorsFrontend = "Frontend";
}
