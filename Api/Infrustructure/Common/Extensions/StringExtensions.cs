namespace RestaurantManagement.Infrustructure.Common.Extensions;

public static class StringExtensions
{
    /// <summary>Trims the value, returning null when nothing but whitespace is left.</summary>
    public static string? TrimToNull(this string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
