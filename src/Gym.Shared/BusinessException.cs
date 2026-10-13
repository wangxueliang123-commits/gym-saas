namespace Gym.Shared;

public class BusinessException : Exception
{
    public BusinessException(int code, string message, object? details = null)
        : base(message)
    {
        Code = code;
        Details = details;
    }

    public int Code { get; }
    public object? Details { get; }
}
