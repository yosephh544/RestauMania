using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Services.Configuration;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums;
using RestaurantManagement.Infrustructure.Models.Configuration;
using Xunit;

namespace RestaurantManagement.Tests;

public sealed class PlatformPaymentTests
{
    private static RestaurantDbContext Database(string name)
        => new(new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseInMemoryDatabase(name)
            .Options);

    private static async Task<RestaurantDbContext> SeededAsync()
    {
        var db = Database("PlatformPayments_" + Guid.NewGuid().ToString("N"));
        db.PaymentProviderSettings.AddRange(
            new PaymentProviderSetting
            {
                Id = Guid.NewGuid(), Code = WireFormat.BankCbe, Name = "Commercial Bank of Ethiopia",
                Kind = "BANK", ProbeUrl = "https://mbreciept.cbe.com.et/{reference}", IsIntegrated = true,
                IsAvailable = true, SortOrder = 20
            },
            new PaymentProviderSetting
            {
                Id = Guid.NewGuid(), Code = WireFormat.BankTelebirr, Name = "Telebirr",
                Kind = "WALLET", ProbeUrl = "https://transactioninfo.ethiotelecom.et/receipt/{reference}",
                IsIntegrated = true, IsAvailable = true, SortOrder = 10
            },
            new PaymentProviderSetting
            {
                Id = Guid.NewGuid(), Code = "SKYPAY", Name = "SkyPay", Kind = "GATEWAY",
                IsIntegrated = false, IsAvailable = false, SortOrder = 30
            });
        await db.SaveChangesAsync();
        return db;
    }

    [Fact]
    public async Task ListsProvidersInDisplayOrder()
    {
        await using var db = await SeededAsync();
        var service = new PlatformPaymentService(db);

        var providers = await service.GetProvidersAsync();

        Assert.Equal(
            new[] { WireFormat.BankTelebirr, WireFormat.BankCbe, "SKYPAY" },
            providers.Select(provider => provider.Code));
        Assert.All(providers.Where(provider => provider.IsIntegrated), provider => Assert.True(provider.IsAvailable));
        Assert.False(providers.Single(provider => provider.Code == "SKYPAY").IsAvailable);
    }

    [Fact]
    public async Task DisablingAProviderPersistsTheChoice()
    {
        await using var db = await SeededAsync();
        var service = new PlatformPaymentService(db);

        var updated = await service.SetAvailabilityAsync(WireFormat.BankTelebirr, false);

        Assert.False(updated.IsAvailable);
        var stored = await db.PaymentProviderSettings.AsNoTracking()
            .SingleAsync(p => p.Code == WireFormat.BankTelebirr);
        Assert.False(stored.IsAvailable);
    }

    [Fact]
    public async Task UnknownProviderIsReportedAsNotFound()
    {
        await using var db = await SeededAsync();
        var service = new PlatformPaymentService(db);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.SetAvailabilityAsync(WireFormat.BankArifPay, false));
    }

    [Fact]
    public async Task PlannedProviderCannotBeEnabled()
    {
        await using var db = await SeededAsync();
        var service = new PlatformPaymentService(db);

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.SetAvailabilityAsync("SKYPAY", true));

        var stored = await db.PaymentProviderSettings.AsNoTracking().SingleAsync(p => p.Code == "SKYPAY");
        Assert.False(stored.IsAvailable);
    }
}
