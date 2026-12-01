using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpsDashboard.Application;

namespace OpsDashboard.Infrastructure;

public static class UsageSeedReader
{
    public static async Task<RawUsage[]> Read(Stream stream, CancellationToken token = default)
    {
        using var json = await JsonDocument.ParseAsync(stream, cancellationToken: token);
        return json.RootElement.EnumerateArray().Select(row =>
        {
            var cost = row.GetProperty("cost_usd");
            var latency = row.GetProperty("p95_ms");
            return new RawUsage(DateOnly.ParseExact(row.GetProperty("date").GetString()!, "yyyy-MM-dd"),
                row.GetProperty("service").GetString()!, row.GetProperty("region").GetString()!,
                row.GetProperty("requests").GetInt64(), row.GetProperty("errors").GetInt64(),
                latency.ValueKind == JsonValueKind.Null ? null : latency.GetDouble(),
                cost.ValueKind == JsonValueKind.Null ? null : cost.GetDecimal(),
                cost.ValueKind == JsonValueKind.Number && !cost.GetRawText().Contains('.') &&
                    !cost.GetRawText().Contains('e', StringComparison.OrdinalIgnoreCase));
        }).ToArray();
    }
}

internal sealed class DatabaseSeeder(IServiceScopeFactory scopes, IConfiguration configuration,
    ILogger<DatabaseSeeder> logger, IUsageCleaner cleaner) : IHostedService
{
    public async Task StartAsync(CancellationToken token)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<UsageDatabase>();
        await database.Database.EnsureCreatedAsync(token);
        await using var transaction = await database.Database.BeginTransactionAsync(token);
        if (await database.Usage.AnyAsync(token)) return;

        var configured = configuration["Data:SeedPath"];
        var path = configured ?? Path.Combine(AppContext.BaseDirectory, "data", "service-usage.json");
        await using var stream = File.OpenRead(path);
        var result = cleaner.Clean(await UsageSeedReader.Read(stream, token));
        var services = result.Records.Select(row => row.Service).Distinct()
            .ToDictionary(service => service.Name);
        var regions = result.Records.Select(row => row.Region).Distinct()
            .ToDictionary(region => region.Code);

        database.Usage.AddRange(result.Records.Select(row => new UsageEntity
        {
            Service = services[row.Service.Name], Region = regions[row.Region.Code], Date = row.Date,
            Requests = row.Requests, Errors = row.Errors, P95Ms = row.P95Ms, CostUsd = row.CostUsd
        }));
        database.Issues.AddRange(result.Issues);
        await database.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        logger.LogInformation("Seeded {UsageCount} usage rows and {IssueCount} data issues",
            result.Records.Count, result.Issues.Count);
    }

    public Task StopAsync(CancellationToken token) => Task.CompletedTask;
}

public static class InfrastructureRegistration
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration) =>
        services.AddDbContext<UsageDatabase>(options => options.UseSqlite(
                configuration.GetConnectionString("Default") ?? "Data Source=opsdashboard.db"))
            .AddScoped<IUsageRepository, UsageRepository>()
            .AddHostedService<DatabaseSeeder>();
}
