using static OpsDashboard.Application.UsageMetrics;

namespace OpsDashboard.Application;

public sealed class AlertService(IUsageRepository repository, CalculationSettings calculations) : IAlertService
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
            var start = WindowStart(filter, rows, end.Value, calculations.CurrentWindowDays);
            return AlertRules.Evaluate(group.Key, serviceRows, start, end.Value, Compare(serviceRows, end, calculations), calculations);
        }).ToArray();
    }
    #endregion
}
