using OpsDashboard.Domain;

namespace OpsDashboard.Application;

public interface IUsageRepository
{
    Task<UsageRecord[]> Usage(UsageFilter filter, CancellationToken token);
    Task<DataIssue[]> Issues(UsageFilter filter, CancellationToken token);
}
