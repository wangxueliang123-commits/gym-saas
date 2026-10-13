namespace Gym.Shared;

public class ApiResponse<T>
{
    public int Code { get; set; }
    public string Message { get; set; } = "ok";
    public T? Data { get; set; }
    public string TraceId { get; set; } = "";

    public static ApiResponse<T> Success(T? data, string traceId) => new()
    {
        Code = ErrorCodes.Ok,
        Message = "ok",
        Data = data,
        TraceId = traceId
    };

    public static ApiResponse<T> Fail(int code, string message, string traceId, T? data = default) => new()
    {
        Code = code,
        Message = message,
        Data = data,
        TraceId = traceId
    };
}
