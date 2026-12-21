namespace RestaurantManagement.Implementation.Interfaces.Common;

public interface ICurrentUserService
{
    Guid? UserId { get; }
    string? Role { get; }
    string? Phone { get; }
    bool IsAuthenticated { get; }

    /// <summary>Checks whether the current user holds the permission right now (database check,
    /// so a permission removed from the role stops working immediately).</summary>
    bool HasPermission(string permission);
}
