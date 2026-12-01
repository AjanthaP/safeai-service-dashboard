namespace OpsDashboard.Application;

public interface IDataIssueService
{
    Task<DataIssue[]> Issues(UsageFilter filter, CancellationToken token);
}
