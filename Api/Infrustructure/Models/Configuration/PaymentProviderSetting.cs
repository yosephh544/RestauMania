namespace RestaurantManagement.Infrustructure.Models.Configuration;

/// <summary>
/// Platform-level registry of payment integrations. SuperAdmin decides which
/// integrations restaurants may use. ProbeUrl is optional because several
/// providers can share a verification service.
/// </summary>
public class PaymentProviderSetting
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    /// <summary>Host probed by the health check; {reference} is replaced by the diagnostic reference.</summary>
    public string? ProbeUrl { get; set; }
    public bool IsIntegrated { get; set; }
    public bool IsAvailable { get; set; } = true;
    public int SortOrder { get; set; }
    public DateTime UpdatedAt { get; set; }
}
