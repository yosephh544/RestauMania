namespace RestaurantManagement.Implementation.Dtos.Configuration;

/// <summary>One payment integration the platform can offer to restaurants.</summary>
public sealed class PaymentProviderDto
{
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public string Kind { get; init; } = "";
    public string? ProbeUrl { get; init; }
    public bool IsIntegrated { get; init; }
    public bool IsAvailable { get; init; }
    public int SortOrder { get; init; }
    public DateTime UpdatedAt { get; init; }
}

/// <summary>Availability switch for one payment integration.</summary>
public sealed class UpdatePaymentProviderRequest
{
    public bool IsAvailable { get; init; }
}
