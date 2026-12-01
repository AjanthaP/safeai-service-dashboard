using static OpsDashboard.Application.UsageMetrics;

namespace OpsDashboard.Application;

#region Records
public sealed record UsageFilter(string? Service, string? Region, DateOnly? From, DateOnly? To, string? Q)
{
    public bool Matches(string service, string region, DateOnly date) =>
        (Service is null || service.Equals(Service, StringComparison.OrdinalIgnoreCase)) &&
        (Region is null || region.Equals(Region, StringComparison.OrdinalIgnoreCase)) &&
        (From is null || date >= From) && (To is null || date <= To) &&
        (Q is null || service.Contains(Q, StringComparison.OrdinalIgnoreCase) ||
            region.Contains(Q, StringComparison.OrdinalIgnoreCase));
}

public sealed record DateRange(DateOnly? Min, DateOnly? Max);
public sealed record Kpi(double? Current, double? Baseline, double? DeltaPct)
{
    public static Kpi Compare(double? current, double? baseline) => new(current, baseline,
        baseline is null or 0 ? null : (current - baseline) / baseline * 100);
}
public sealed record Summary(Kpi RequestsPerDay, Kpi ErrorRatePct, Kpi P95Ms, Kpi CostPerDay);
public sealed record Point(DateOnly Date, double? Value);
public sealed record Alert(string Service, string Kind, string Message, string Metric, double? Current, double? Baseline);
public sealed record ServiceHealth(string Service, string Region, string Status, Summary Metrics, Point[] Sparkline);
#endregion

public enum Metric { ErrorRate, P95, Requests, Cost }

public sealed class DashboardService(IUsageRepository repository) : IDashboardService
{
    #region Constants
    private const string HealthyStatus = "healthy";
    #endregion

    #region Public Methods
    public async Task<Summary> Summary(UsageFilter filter, CancellationToken token)
    {
        var rows = await repository.Usage(filter, token);
        return Compare(rows, Latest(rows));
    }

    public async Task<Point[]> Trend(UsageFilter filter, Metric metric, CancellationToken token)
    {
        var rows = await repository.Usage(filter, token);
        return rows.Length == 0 ? [] : Series(rows, rows.Min(row => row.Date),
            rows.Max(row => row.Date), metric);
    }

    public async Task<ServiceHealth[]> Health(UsageFilter filter, CancellationToken token)
    {
        var rows = await repository.Usage(filter, token);
        var end = Latest(rows);
        if (end is null) return [];
        return rows.GroupBy(row => (Service: row.Service.Name, Region: row.Region.Code)).OrderBy(group => group.Key.Service)
            .Select(group =>
            {
                var serviceRows = group.ToArray();
                var summary = Compare(serviceRows, end);
                var status = AlertRules.Evaluate(group.Key.Service, serviceRows, WindowStart(filter, rows, end.Value), end.Value, summary)
                    .OrderBy(alert => alert.Kind switch { AlertRules.PossiblyDown => 0, AlertRules.Worsening => 1, _ => 2 })
                    .FirstOrDefault()?.Kind ?? HealthyStatus;
                return new ServiceHealth(group.Key.Service, group.Key.Region, status, summary,
                    Series(serviceRows, AtLeast(filter.From ?? rows.Min(row => row.Date), DaysBefore(end.Value, 13)),
                        end.Value, Metric.ErrorRate));
            }).ToArray();
    }
    #endregion
}
