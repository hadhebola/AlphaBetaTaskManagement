using Microsoft.EntityFrameworkCore;

namespace TaskManagement.Api.Data;


public sealed class DatabaseInitializer(
    IServiceProvider services,
    IConfiguration configuration,
    ILogger<DatabaseInitializer> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if (db.Database.GetMigrations().Any())
        {
            await db.Database.MigrateAsync(cancellationToken);
        }
        else
        {
            logger.LogWarning(
                "No EF Core migrations found; falling back to EnsureCreated. " +
                "Generate them with: dotnet ef migrations add InitialCreate -p src/TaskManagement.Api -o Data/Migrations");
            await db.Database.EnsureCreatedAsync(cancellationToken);
        }

        if (configuration.GetValue<bool>("Seed:Enabled"))
        {
            await DbSeeder.SeedAsync(scope.ServiceProvider, cancellationToken);
            logger.LogInformation("Seed data ready. Demo login: {Email} / {Password}", DbSeeder.DemoEmail, DbSeeder.DemoPassword);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
