using System.Security.Claims;
using Microsoft.AspNetCore.Identity;

namespace EduHub.Api.Data;

/// <summary>
/// Development seed: the roles Admin and Member plus one sample administrator.
/// The account comes from configuration (Seed:Admin:Email and Seed:Admin:Password), never from code.
/// </summary>
public static class IdentitySeeder
{
    public const string AdminRole = "Admin";
    public const string MemberRole = "Member";
    public const string PermissionClaim = "Permission";
    public const string CoursesDeletePermission = "courses.delete";

    public static async Task SeedAsync(IServiceProvider services, IConfiguration config)
    {
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var name in new[] { AdminRole, MemberRole })
            if (!await roles.RoleExistsAsync(name))
                await roles.CreateAsync(new IdentityRole(name));

        var email = config["Seed:Admin:Email"];
        var password = config["Seed:Admin:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;

        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        if (await users.FindByEmailAsync(email) is not null) return;

        var admin = new ApplicationUser
        {
            UserName = email, Email = email, EmailConfirmed = true,
            FirstName = "Quản trị", LastName = "EduHub",
        };
        var created = await users.CreateAsync(admin, password);
        if (!created.Succeeded)
            throw new InvalidOperationException(
                "Cannot seed the admin account: " + string.Join("; ", created.Errors.Select(e => e.Description)));

        await users.AddToRoleAsync(admin, AdminRole);
        await users.AddClaimAsync(admin, new Claim(PermissionClaim, CoursesDeletePermission));
    }
}
