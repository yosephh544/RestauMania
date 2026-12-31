namespace RestaurantManagement.Implementation.Dtos.Authorization;

public class UserResponse
{
    public Guid Id { get; init; }
    public Guid? RestaurantId { get; init; }
    public Guid? BranchId { get; init; }
    /// <summary>Branches the member can work in. A manager may have several; other roles have one.</summary>
    public List<Guid> BranchIds { get; init; } = new();
    public string FullName { get; init; } = default!;
    public string Username { get; init; } = default!;
    public string? Phone { get; init; }
    public string Role { get; init; } = default!;
    public bool IsActive { get; init; }
    public bool HasPassword { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }
    public List<UserDefaultShiftResponse> DefaultShifts { get; init; } = new();
}

public class UserDefaultShiftResponse
{
    public Guid Id { get; init; }
    public string Name { get; init; } = default!;
    public int StartMinutes { get; init; }
    public int EndMinutes { get; init; }
    public bool CrossesMidnight => EndMinutes <= StartMinutes;
}
