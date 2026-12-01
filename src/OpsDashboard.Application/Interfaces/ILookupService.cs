namespace OpsDashboard.Application;

public interface ILookupService
{
    Task<string[]> Services(UsageFilter filter, CancellationToken token);
    Task<string[]> Regions(UsageFilter filter, CancellationToken token);
    Task<DateRange> Range(UsageFilter filter, CancellationToken token);
}
