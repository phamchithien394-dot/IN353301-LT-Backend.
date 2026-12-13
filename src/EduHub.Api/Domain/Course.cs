namespace EduHub.Api.Domain;

/// <summary>A course members can register for.</summary>
public class Course
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public int Capacity { get; set; }
    public decimal Fee { get; set; }
    public List<Registration> Registrations { get; set; } = new();
}
