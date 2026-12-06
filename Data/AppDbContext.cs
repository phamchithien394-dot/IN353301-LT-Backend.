using EduHub.Api.Domain;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Api.Data;

/// <summary>EF Core context: the EduHub tables plus the ASP.NET Core Identity tables (AspNetUsers, AspNetRoles, ...).</summary>
public class AppDbContext : IdentityDbContext<ApplicationUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Member> Members => Set<Member>();
    public DbSet<Registration> Registrations => Set<Registration>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        base.OnModelCreating(mb);   // maps the Identity tables; must come first
        mb.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
