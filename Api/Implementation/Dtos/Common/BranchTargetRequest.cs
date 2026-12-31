namespace RestaurantManagement.Implementation.Dtos.Common;

/// <summary>
/// Lets the Owner apply a configuration change to more branches than the one they are working in.
/// The current branch is always included; leaving both fields out changes only that branch.
/// </summary>
public abstract class BranchTargetRequest
{
    /// <summary>Apply to every active branch of the restaurant.</summary>
    public bool AllBranches { get; set; }

    /// <summary>Further branches to apply to. Ignored when <see cref="AllBranches"/> is set.</summary>
    public List<Guid>? BranchIds { get; set; }
}
