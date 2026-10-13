namespace Gym.Shared;

public static class ErrorCodes
{
    public const int Ok = 0;
    public const int ValidationFailed = 40001;
    public const int TokenExpired = 40101;
    public const int Unauthorized = 40102;
    public const int StoreForbidden = 40301;
    public const int FeatureNotEnabled = 40302;
    public const int PermissionDenied = 40303;
    public const int NotFound = 40401;
    public const int MemberNotFound = 40401;
    public const int CardTypeNotFound = 40402;
    public const int MemberCardNotFound = 40403;
    public const int CheckinNotFound = 40404;
    public const int Conflict = 40900;
    public const int ClassFull = 40901;
    public const int CardExpired = 40902;
    public const int InsufficientTimes = 40903;
    public const int DuplicateSubmit = 40904;
    public const int DuplicatePhone = 40905;
    public const int TooManyRequests = 42901;
    public const int ServerError = 50001;
    public const int NotImplemented = 50100;

    public static int ToHttpStatus(int code) => code <= 0 ? 200 : code / 100;
}
