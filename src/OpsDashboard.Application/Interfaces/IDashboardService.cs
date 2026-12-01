namespace OpsDashboard.Application;

public interface IDashboardService
{
    Task<Summary> Summary(UsageFilter filter, CancellationToken token);
    Task<Point[]> Trend(UsageFilter filter, Metric metric, CancellationToken token);
    Task<ServiceHealth[]> Health(UsageFilter filter, CancellationToken token);
}
