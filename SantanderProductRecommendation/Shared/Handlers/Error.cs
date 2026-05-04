namespace SantanderProductRecommendation.Shared.Handlers;

public record Error(string Code, string Message)
{
    public static readonly Error None = new(string.Empty, string.Empty);
    public static readonly Error NullValue = new("Error.NullValue", "Null value was provided");
    public static readonly Error NotFound = new("Error.NotFound", "Resource not found");
    public static readonly Error Validation = new("Error.Validation", "Validation failed");
    public static readonly Error Unauthorized = new("Error.Unauthorized", "Unauthorized access");
    public static readonly Error Conflict = new("Error.Conflict", "Resource conflict");
    public static readonly Error InternalServerError = new("Error.InternalServerError", "Internal server error");
    
    public static implicit operator string(Error error) => error.Code;
}
