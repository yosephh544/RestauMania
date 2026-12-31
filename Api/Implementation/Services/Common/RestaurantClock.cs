namespace RestaurantManagement.Implementation.Services.Common;

/// <summary>
/// Restaurant calendar days in East Africa Time (UTC+3, no daylight saving), the same
/// offset shifts use. Timestamps are stored in UTC; money is reported per local day.
/// </summary>
public static class RestaurantClock
{
    public const int OffsetHours = 3;

    public static DateOnly Today() => ToLocalDay(DateTime.UtcNow);

    public static DateOnly ToLocalDay(DateTime utc) => DateOnly.FromDateTime(utc.AddHours(OffsetHours));

    /// <summary>UTC instant at which the local day begins.</summary>
    public static DateTime StartOfDayUtc(DateOnly day) =>
        DateTime.SpecifyKind(day.ToDateTime(TimeOnly.MinValue).AddHours(-OffsetHours), DateTimeKind.Utc);
}
