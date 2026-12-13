namespace ArchBudget.Application.Common;

public enum OperationErrorKind
{
    None = 0,
    Validation = 1,
    Unauthorized = 2,
    Forbidden = 3,
    NotFound = 4,
    Conflict = 5
}

public sealed record OperationResult<T>(
    bool IsSuccess,
    T? Value,
    OperationErrorKind ErrorKind,
    string? ErrorMessage);

public static class OperationResult
{
    public static OperationResult<T> Success<T>(T value) =>
        new(true, value, OperationErrorKind.None, null);

    public static OperationResult<T> Failure<T>(OperationErrorKind kind, string message) =>
        new(false, default, kind, message);
}
