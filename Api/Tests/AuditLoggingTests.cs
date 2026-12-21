using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Services.Common.Auditing;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Models.Identity;
using RestaurantManagement.Infrustructure.Models.Menu;
using Serilog;
using Serilog.Extensions.Logging;
using Serilog.Filters;
using Serilog.Formatting.Compact;
using Xunit;

namespace RestaurantManagement.Tests;

/// <summary>The file audit trail: every save is recorded, secrets are masked, failures leave nothing.</summary>
public sealed class AuditLoggingTests
{
    private sealed class Recorder : IAuditLog
    {
        public List<(string Action, string Entity, string Id, Guid? RestaurantId, IReadOnlyDictionary<string, object?> Changes)> Changes { get; } = new();
        public List<(string Event, string Outcome, string? Username)> Security { get; } = new();

        void IAuditLog.Change(string action, string entity, string entityId, Guid? restaurantId, Guid? branchId,
            IReadOnlyDictionary<string, object?> changes) => Changes.Add((action, entity, entityId, restaurantId, changes));

        void IAuditLog.Security(string eventName, string outcome, string? username, Guid? userId, string? detail) =>
            Security.Add((eventName, outcome, username));
    }

    private static RestaurantDbContext Database(IAuditLog log, string? name = null) =>
        new(new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseInMemoryDatabase(name ?? "Audit_" + Guid.NewGuid().ToString("N"))
            .AddInterceptors(new AuditSaveChangesInterceptor(log))
            .Options);

    [Fact]
    public async Task Create_update_and_delete_are_each_recorded_with_their_values()
    {
        var log = new Recorder();
        var name = "Audit_" + Guid.NewGuid().ToString("N");
        var restaurantId = Guid.NewGuid();
        var category = new MenuCategory { Id = Guid.NewGuid(), RestaurantId = restaurantId, Name = "Food", IsActive = true };

        await using (var db = Database(log, name))
        {
            db.MenuCategories.Add(category);
            await db.SaveChangesAsync();

            category.Name = "Mains";
            await db.SaveChangesAsync();

            db.MenuCategories.Remove(category);
            await db.SaveChangesAsync();
        }

        Assert.Equal(new[] { "create", "update", "delete" }, log.Changes.Select(c => c.Action));
        Assert.All(log.Changes, c =>
        {
            Assert.Equal("MenuCategory", c.Entity);
            Assert.Equal(category.Id.ToString(), c.Id);
            Assert.Equal(restaurantId, c.RestaurantId);
        });

        Assert.Equal("Food", log.Changes[0].Changes["Name"]);
        var rename = Assert.IsType<Dictionary<string, object?>>(Assert.Single(log.Changes[1].Changes).Value);
        Assert.Equal("Food", rename["old"]);
        Assert.Equal("Mains", rename["new"]);
        Assert.Equal("Mains", log.Changes[2].Changes["Name"]);
    }

    [Fact]
    public async Task Password_and_pin_hashes_are_never_written()
    {
        var log = new Recorder();
        var user = new User { Id = Guid.NewGuid(), FullName = "Abebe", Username = "abebe", PasswordHash = "real-hash", PinHash = "pin-hash" };
        await using (var db = Database(log))
        {
            db.Users.Add(user);
            await db.SaveChangesAsync();
            user.PasswordHash = "new-hash";
            await db.SaveChangesAsync();
        }

        Assert.Equal(AuditSaveChangesInterceptor.Masked, log.Changes[0].Changes["PasswordHash"]);
        Assert.Equal(AuditSaveChangesInterceptor.Masked, log.Changes[0].Changes["PinHash"]);
        var change = Assert.IsType<Dictionary<string, object?>>(log.Changes[1].Changes["PasswordHash"]);
        Assert.Equal(AuditSaveChangesInterceptor.Masked, change["old"]);
        Assert.Equal(AuditSaveChangesInterceptor.Masked, change["new"]);
        Assert.DoesNotContain(log.Changes.SelectMany(c => c.Changes.Values), v => Equals(v, "real-hash") || Equals(v, "pin-hash"));
    }

    [Theory]
    [InlineData("PasswordHash", true)]
    [InlineData("WebhookSecret", true)]
    [InlineData("TokenHash", true)]
    [InlineData("DeviceToken", true)]
    [InlineData("CodeHash", true)]
    [InlineData("Pin", true)]
    [InlineData("FullName", false)]
    [InlineData("CbeAccountNumber", false)]
    [InlineData("Code", false)]
    public void Sensitive_fields_are_recognised(string property, bool sensitive) =>
        Assert.Equal(sensitive, AuditSaveChangesInterceptor.IsSensitive(property));

    [Fact]
    public async Task Saving_without_real_changes_writes_nothing()
    {
        var log = new Recorder();
        var category = new MenuCategory { Id = Guid.NewGuid(), Name = "Food", IsActive = true };
        await using var db = Database(log);
        db.MenuCategories.Add(category);
        await db.SaveChangesAsync();
        log.Changes.Clear();

        category.Name = "Food";
        await db.SaveChangesAsync();

        Assert.Empty(log.Changes);
    }

    [Fact]
    public async Task A_failed_save_leaves_no_audit_entry()
    {
        var log = new Recorder();
        var id = Guid.NewGuid();
        var name = "Audit_" + Guid.NewGuid().ToString("N");
        await using (var db = Database(log, name))
        {
            db.MenuCategories.Add(new MenuCategory { Id = id, Name = "Food", IsActive = true });
            await db.SaveChangesAsync();
        }
        log.Changes.Clear();

        await using (var db = Database(log, name))
        {
            db.MenuCategories.Add(new MenuCategory { Id = id, Name = "Duplicate", IsActive = true });
            await Assert.ThrowsAnyAsync<Exception>(() => db.SaveChangesAsync());
        }

        Assert.Empty(log.Changes);
    }

    [Fact]
    public async Task Audit_events_reach_only_the_audit_file()
    {
        var directory = Path.Combine(Path.GetTempPath(), "audit_" + Guid.NewGuid().ToString("N"));
        var auditPath = Path.Combine(directory, "audit.json");
        var appPath = Path.Combine(directory, "app.log");
        var serilog = new LoggerConfiguration()
            .MinimumLevel.Information()
            .Enrich.FromLogContext()
            .WriteTo.Logger(l => l.Filter.ByIncludingOnly(Matching.FromSource(AuditLog.Category))
                .WriteTo.File(new RenderedCompactJsonFormatter(), auditPath))
            .WriteTo.Logger(l => l.Filter.ByExcluding(Matching.FromSource(AuditLog.Category))
                .WriteTo.File(appPath))
            .CreateLogger();

        using (var factory = new SerilogLoggerFactory(serilog, dispose: true))
        {
            var log = new AuditLog(factory, new HttpContextAccessor());
            var category = new MenuCategory { Id = Guid.NewGuid(), Name = "Food", IsActive = true };
            await using (var db = Database(log))
            {
                db.MenuCategories.Add(category);
                await db.SaveChangesAsync();
            }
            log.Security("signin", "failed", "abebe", detail: "password: wrong credentials");
            Microsoft.Extensions.Logging.LoggerExtensions.LogInformation(factory.CreateLogger("Other"), "ordinary app message");
        }

        var audit = await File.ReadAllLinesAsync(auditPath);
        Assert.Equal(2, audit.Length);
        Assert.Contains("\"Action\":\"create\"", audit[0]);
        Assert.Contains("\"Entity\":\"MenuCategory\"", audit[0]);
        Assert.Contains("\"ActorId\":\"system\"", audit[0]);
        Assert.Contains("\"Event\":\"signin\"", audit[1]);
        Assert.Contains("\"Username\":\"abebe\"", audit[1]);

        var app = await File.ReadAllTextAsync(appPath);
        Assert.Contains("ordinary app message", app);
        Assert.DoesNotContain("MenuCategory", app);
        Directory.Delete(directory, recursive: true);
    }
}
