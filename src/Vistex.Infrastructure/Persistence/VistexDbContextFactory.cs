using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Vistex.Infrastructure.Persistence;

public sealed class VistexDbContextFactory : IDesignTimeDbContextFactory<VistexDbContext>
{
    public VistexDbContext CreateDbContext(string[] args)
    {
        var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Development";

        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile($"appsettings.{environment}.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = configuration.GetConnectionString("Postgres")
            ?? "Host=localhost;Port=5432;Database=vistex;Username=vistex;Password=vistex";

        var optionsBuilder = new DbContextOptionsBuilder<VistexDbContext>();
        optionsBuilder.UseNpgsql(connectionString);

        return new VistexDbContext(optionsBuilder.Options);
    }
}
