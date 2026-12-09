namespace Business.Common;

public enum ServiceError
{
    None,
    Validation,
    NotFound,
    Conflict,
    Unprocessable
}

public class ServiceResult<T>
{
    private ServiceResult(bool isSuccess, T? value, ServiceError error, string? message)
    {
        IsSuccess = isSuccess;
        Value = value;
        Error = error;
        Message = message;
    }

    public bool IsSuccess { get; }

    public T? Value { get; }

    public ServiceError Error { get; }

    public string? Message { get; }

    public static ServiceResult<T> Ok(T value) =>
        new(true, value, ServiceError.None, null);

    public static ServiceResult<T> Fail(ServiceError error, string message) =>
        new(false, default, error, message);
}
