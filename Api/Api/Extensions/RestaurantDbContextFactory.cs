using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using RestaurantManagement.Infrustructure.Data;

namespace RestaurantManagement.Api.Extensions;

public sealed class RestaurantDbContextFactory : IDesignTimeDbContextFactory<RestaurantDbContext>
{
    public RestaurantDbContext CreateDbContext(string[] args)
    {
        var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        // EF commands touch the production database only when Production is set explicitly.
        if (string.IsNullOrWhiteSpace(environment))
            environment = "Development";

        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile($"appsettings.{environment}.json", optional: false)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured to run EF Core commands.");

        var options = new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseSqlServer(connectionString, sql => sql.MigrationsAssembly("RestaurantManagement.Api"))
            .Options;

        return new RestaurantDbContext(options);
    }
}
