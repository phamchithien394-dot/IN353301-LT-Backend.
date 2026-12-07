namespace EduHub.EmailWorker;

/// <summary>Same shape as the event the API publishes (JSON, camelCase).</summary>
public record RegistrationCreated(
    int RegistrationId, int MemberId, string MemberEmail, int CourseId, string CourseTitle, DateTimeOffset OccurredAt);
