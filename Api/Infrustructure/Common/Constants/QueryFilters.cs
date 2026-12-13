namespace RestaurantManagement.Infrustructure.Common.Constants;

/// <summary>Status filter words the list endpoints accept besides real enum values.</summary>
public static class QueryFilters
{
    /// <summary>No status filter.</summary>
    public const string All = "ALL";

    /// <summary>Anything still waiting on someone (e.g. pending or approved password resets).</summary>
    public const string Open = "OPEN";

    /// <summary>Older spelling of <see cref="Open"/> still sent by some clients.</summary>
    public const string Active = "ACTIVE";

    public const string Resolved = "RESOLVED";

    public static bool IsAll(string? value) =>
        string.IsNullOrWhiteSpace(value) || value.Trim().Equals(All, StringComparison.OrdinalIgnoreCase);
}
