using static OpsDashboard.Application.UsageMetrics;

namespace OpsDashboard.Application;

public sealed class AlertService(IUsageRepository repository) : IAlertService
{
    #region Public Methods
    public async Task<Alert[]> Alerts(UsageFilter filter, CancellationToken token)
    {
        var rows = await repository.Usage(filter, token);
        var end = Latest(rows);
        if (end is null) return [];
        return rows.GroupBy(row => row.Service.Name).OrderBy(group => group.Key).SelectMany(group =>
        {
            var serviceRows = group.ToArray();
            return AlertRules.Evaluate(group.Key, serviceRows, WindowStart(filter, rows, end.Value), end.Value, Compare(serviceRows, end));
        }).ToArray();
    }
    #endregion
}
