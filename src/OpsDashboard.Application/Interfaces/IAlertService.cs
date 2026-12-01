namespace OpsDashboard.Application;

public interface IAlertService
{
    Task<Alert[]> Alerts(UsageFilter filter, CancellationToken token);
}
