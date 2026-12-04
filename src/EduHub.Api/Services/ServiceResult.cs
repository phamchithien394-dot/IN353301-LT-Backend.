namespace EduHub.Api.Services;

public enum ErrorKind { None, NotFound, Conflict }

/// <summary>
/// Outcome of a service call. Services know nothing about HTTP; the controller turns
/// <see cref="ErrorKind"/> into 404 or 409.
/// </summary>
public record ServiceResult<T>(T? Value, ErrorKind Error = ErrorKind.None, string? Message = null)
{
    public static ServiceResult<T> Ok(T value) => new(value);
    public static ServiceResult<T> NotFound(string message) => new(default, ErrorKind.NotFound, message);
    public static ServiceResult<T> Conflict(string message) => new(default, ErrorKind.Conflict, message);
}
