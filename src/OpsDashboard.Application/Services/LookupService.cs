namespace OpsDashboard.Application;

public sealed class LookupService(IUsageRepository repository) : ILookupService
{
    #region Public Methods
    public async Task<string[]> Services(UsageFilter filter, CancellationToken token) =>
        (await repository.Usage(filter, token)).Select(row => row.Service.Name).Distinct().Order().ToArray();

    public async Task<string[]> Regions(UsageFilter filter, CancellationToken token) =>
        (await repository.Usage(filter, token)).Select(row => row.Region.Code).Distinct().Order().ToArray();

    public async Task<DateRange> Range(UsageFilter filter, CancellationToken token)
    {
        var rows = await repository.Usage(filter, token);
        return rows.Length == 0 ? new(null, null) : new(rows.Min(row => row.Date), rows.Max(row => row.Date));
    }
    #endregion
}
