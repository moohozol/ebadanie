namespace RadzenBlazorTemplate.Models;

public sealed class Result<T>
{
    private Result(bool isSuccess, T value, string error)
    {
        IsSuccess = isSuccess;
        Value = value;
        Error = error;
    }

    public bool IsSuccess { get; }
    public T Value { get; }
    public string Error { get; }

    public static Result<T> Success(T value) => new(true, value, null);

    public static Result<T> Failure(string error)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        return new Result<T>(false, default, error);
    }

    public static Result<T> FromException(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return Failure(string.IsNullOrWhiteSpace(exception.Message) ? exception.GetType().Name : exception.Message);
    }
}