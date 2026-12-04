using EduHub.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EduHub.Api.Data.Configurations;

public class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> b)
    {
        b.ToTable("courses", t => t.HasCheckConstraint("ck_courses_capacity", "\"Capacity\" > 0"));
        b.HasKey(c => c.Id);
        b.Property(c => c.Title).IsRequired().HasMaxLength(200);
        b.Property(c => c.Fee).HasPrecision(18, 2);
        b.HasIndex(c => c.Title).IsUnique();
    }
}
