namespace RestaurantManagement.Infrustructure.Models.Identity;

/// <summary>
/// A branch a Manager is assigned to. Managers may hold several; other staff live in a
/// single home branch and Owners work across every branch of the restaurant.
/// </summary>
public class UserBranch
{
    public Guid UserId { get; set; }
    public User User { get; set; } = default!;

    public Guid BranchId { get; set; }
    public Tenancy.Branch Branch { get; set; } = default!;
}
