using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.DependencyInjection;

namespace OpsDashboard.Application;

public static class ServiceRegistration
{
    public static IServiceCollection AddApplication(this IServiceCollection services, CalculationSettings calculations)
    {
        Validator.ValidateObject(calculations, new ValidationContext(calculations), validateAllProperties: true);
        return services
            .AddSingleton(calculations)
            .AddSingleton<IUsageCleaner, UsageCleaner>()
            .AddScoped<IDashboardService, DashboardService>()
            .AddScoped<IAlertService, AlertService>()
            .AddScoped<ILookupService, LookupService>()
            .AddScoped<IDataIssueService, DataIssueService>();
    }
}
