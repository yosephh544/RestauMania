namespace RestaurantManagement.Infrustructure.Common.Constants;

/// <summary>JWT claim names that scope a signed-in staff session to a tenant.</summary>
public static class TenantClaimNames
{
    public const string RestaurantId = "restaurantId";
    public const string BranchId = "branchId";
}

/// <summary>JWT claim names that bind an access token to its server-side sign-in session.</summary>
public static class SessionClaimNames
{
    /// <summary>Id of the refresh token issued together with the access token.</summary>
    public const string SessionId = "sessionId";
}

/// <summary>Request headers the platform SuperAdmin uses to select a tenant or branch.</summary>
public static class TenantHeaders
{
    public const string RestaurantId = "X-Restaurant-Id";
    public const string BranchId = "X-Branch-Id";
}

/// <summary>The branch every restaurant is registered with, built from its address and contacts.</summary>
public static class MainBranch
{
    public const string Code = "MAIN";
    public const string Name = "Main Branch";
}
