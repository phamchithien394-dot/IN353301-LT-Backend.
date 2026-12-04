namespace EduHub.Api.Domain;

public enum RegistrationStatus
{
    Pending,
    Confirmed,
    Cancelled,
}

/// <summary>One member registering for one course (a member can register for a course only once).</summary>
public class Registration
{
    public int Id { get; set; }
    public int MemberId { get; set; }
    public int CourseId { get; set; }
    public RegistrationStatus Status { get; set; } = RegistrationStatus.Pending;
    public DateTime RegisteredAt { get; set; }

    public Member Member { get; set; } = null!;
    public Course Course { get; set; } = null!;
}
