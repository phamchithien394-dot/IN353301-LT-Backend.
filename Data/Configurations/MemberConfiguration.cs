using EduHub.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EduHub.Api.Data.Configurations;

public class MemberConfiguration : IEntityTypeConfiguration<Member>
{
    public void Configure(EntityTypeBuilder<Member> b)
    {
        b.ToTable("members");
        b.HasKey(m => m.Id);
        b.Property(m => m.FullName).IsRequired().HasMaxLength(100);
        b.Property(m => m.Email).IsRequired().HasMaxLength(150);
        b.HasIndex(m => m.Email).IsUnique();
    }
}
