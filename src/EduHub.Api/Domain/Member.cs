namespace EduHub.Api.Domain;

/// <summary>A student or staff member of EduHub.</summary>
public class Member
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public List<Registration> Registrations { get; set; } = new();
}
