namespace RestaurantManagement.Infrustructure.Common.Constants;

/// <summary>
/// Machine-readable codes returned in <c>ApiResponse.ErrorCode</c>. Clients branch on
/// these values, so they are part of the API contract: change them only together with
/// the Angular and mobile clients.
/// </summary>
public static class ErrorCodes
{
    public const string BadRequest = "BAD_REQUEST";
    public const string Unauthorized = "UNAUTHORIZED";
    public const string Forbidden = "FORBIDDEN";
    public const string NotFound = "NOT_FOUND";
    public const string Conflict = "CONFLICT";
    public const string ValidationError = "VALIDATION_ERROR";
    public const string RateLimited = "RATE_LIMITED";
    public const string ServiceUnavailable = "SERVICE_UNAVAILABLE";
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";
    public const string InternalServerError = "INTERNAL_SERVER_ERROR";
    public const string UnexpectedException = "UNEXPECTED_EXCEPTION";

    public const string LoginKeyExpired = "LOGIN_KEY_EXPIRED";
    public const string EncryptedLoginRequired = "ENCRYPTED_LOGIN_REQUIRED";

    public const string InventoryDisabled = "INVENTORY_DISABLED";
    public const string FinanceDisabled = "FINANCE_DISABLED";
    public const string OnlineServicesDisabled = "ONLINE_SERVICES_DISABLED";
}
