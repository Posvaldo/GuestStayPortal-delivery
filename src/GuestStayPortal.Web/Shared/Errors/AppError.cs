namespace GuestStayPortal.Web.Shared.Errors;

public enum ErrorCode
{
    Validation,
    Unauthenticated,
    Forbidden,
    NotFound,
    Conflict,
    BusinessRule,
    RateLimited,
    Internal,
}

/// <summary>Uniform error body returned to clients.</summary>
public sealed record ErrorBody(string Code, string Message, IReadOnlyDictionary<string, string>? Fields);

/// <summary>Expected application error with a stable code and HTTP status.</summary>
public sealed class AppError : Exception
{
    public AppError(ErrorCode code, string message, IReadOnlyDictionary<string, string>? fields = null)
        : base(message)
    {
        Code = code;
        Fields = fields;
    }

    public ErrorCode Code { get; }

    public IReadOnlyDictionary<string, string>? Fields { get; }

    public int Status => Code switch
    {
        ErrorCode.Validation => 400,
        ErrorCode.Unauthenticated => 401,
        ErrorCode.Forbidden => 403,
        ErrorCode.NotFound => 404,
        ErrorCode.Conflict => 409,
        ErrorCode.BusinessRule => 422,
        ErrorCode.RateLimited => 429,
        _ => 500,
    };

    /// <summary>
    /// Any exception that is not an <see cref="AppError"/> becomes a generic
    /// internal error: its message and details never reach the client.
    /// </summary>
    public static ErrorBody ToErrorBody(Exception ex) => ex is AppError error
        ? new ErrorBody(WireCode(error.Code), error.Message, error.Fields)
        : new ErrorBody(WireCode(ErrorCode.Internal), "Unexpected error", null);

    private static string WireCode(ErrorCode code) => code switch
    {
        ErrorCode.Validation => "VALIDATION",
        ErrorCode.Unauthenticated => "UNAUTHENTICATED",
        ErrorCode.Forbidden => "FORBIDDEN",
        ErrorCode.NotFound => "NOT_FOUND",
        ErrorCode.Conflict => "CONFLICT",
        ErrorCode.BusinessRule => "BUSINESS_RULE",
        ErrorCode.RateLimited => "RATE_LIMITED",
        _ => "INTERNAL",
    };
}
