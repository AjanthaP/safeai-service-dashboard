namespace OpsDashboard.Application;

public sealed class DataIssueService(IUsageRepository repository) : IDataIssueService
{
    #region Public Methods
    public Task<DataIssue[]> Issues(UsageFilter filter, CancellationToken token) => repository.Issues(filter, token);
    #endregion
}
