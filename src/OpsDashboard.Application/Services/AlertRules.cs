using System.Globalization;
using OpsDashboard.Domain;
using AlertMessages = OpsDashboard.Application.ApplicationMessages.Alerts;

namespace OpsDashboard.Application;

internal static class AlertRules
{
    #region Constants
    internal const string PossiblyDown = "possiblyDown";
    internal const string Worsening = "worsening";
    private const string TrafficDrop = "trafficDrop";
    private const string ErrorRateMetric = "errorRate";
    private const string LatencyMetric = "p95";
    private const string MissingOrZeroDaysMetric = "missingOrZeroDays";
    private const string RequestsMetric = "requests";
    private const string MessageSeparator = " ";
    #endregion

    #region Internal Methods
    internal static IEnumerable<Alert> Evaluate(string service, UsageRecord[] rows, DateOnly start, DateOnly end,
        Summary summary, CalculationSettings calculations)
    {
        var error = summary.ErrorRatePct;
        var latency = summary.P95Ms;
        var errorsWorsened = error.Current > calculations.MinimumErrorRatePct &&
            error.Current > error.Baseline * calculations.ErrorRateMultiplier;
        var latencyWorsened = latency.Current > latency.Baseline * calculations.LatencyMultiplier;
        var latencyMessage = latencyWorsened
            ? string.Format(CultureInfo.CurrentCulture, AlertMessages.LatencyIncreaseFormat, latency.Baseline, latency.Current)
            : string.Empty;
        if (errorsWorsened)
        {
            var message = string.Format(CultureInfo.CurrentCulture, AlertMessages.ErrorRateIncreaseFormat, error.Baseline, error.Current);
            yield return new(service, Worsening, (message + MessageSeparator + latencyMessage).TrimEnd(),
                ErrorRateMetric, error.Current, error.Baseline);
        }
        else if (latencyWorsened)
            yield return new(service, Worsening, latencyMessage, LatencyMetric, latency.Current, latency.Baseline);

        var windowLength = end.DayNumber - start.DayNumber + 1;
        var recent = rows.Where(row => row.Date >= start && row.Date <= end).ToArray();
        var byDay = recent.ToLookup(row => row.Date);
        var missing = windowLength - byDay.Count;
        var zero = byDay.Count(day => day.All(row => row.HasValidCounts && row.Requests == 0));
        if (missing + zero > 0)
            yield return new(service, PossiblyDown,
                string.Format(CultureInfo.CurrentCulture, AlertMessages.MissingOrZeroDaysFormat, missing + zero, windowLength),
                MissingOrZeroDaysMetric, missing + zero, null);

        var traffic = summary.RequestsPerDay;
        if (traffic.Current < traffic.Baseline * calculations.TrafficDropRatio)
            yield return new(service, TrafficDrop,
                string.Format(CultureInfo.CurrentCulture, AlertMessages.TrafficDropFormat, traffic.Baseline, traffic.Current),
                RequestsMetric, traffic.Current, traffic.Baseline);
    }
    #endregion
}
