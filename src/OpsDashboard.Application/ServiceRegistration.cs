using Microsoft.Extensions.DependencyInjection;

namespace OpsDashboard.Application;

public static class ServiceRegistration
{
    public static IServiceCollection AddApplication(this IServiceCollection services) => services
        .AddSingleton<IUsageCleaner, UsageCleaner>()
        .AddScoped<IDashboardService, DashboardService>()
        .AddScoped<IAlertService, AlertService>()
        .AddScoped<ILookupService, LookupService>()
        .AddScoped<IDataIssueService, DataIssueService>();
}
