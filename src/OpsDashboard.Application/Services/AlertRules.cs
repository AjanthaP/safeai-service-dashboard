using System.Globalization;
using OpsDashboard.Domain;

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
    private const string LatencyIncreaseFormat = "p95 latency rose from {0:0} ms to {1:0} ms.";
    private const string ErrorRateIncreaseFormat = "Error rate rose from {0:0.00}% to {1:0.00}%.";
    private const string MissingOrZeroDaysFormat = "{0} of the last {1} days had missing data or zero requests.";
    private const string TrafficDropFormat = "Requests per day fell from {0:N0} to {1:N0}.";
    #endregion

    #region Internal Methods
    internal static IEnumerable<Alert> Evaluate(string service, UsageRecord[] rows, DateOnly start, DateOnly end, Summary summary)
    {
        var error = summary.ErrorRatePct;
        var latency = summary.P95Ms;
        var errorsWorsened = error.Current > 1 && error.Current > error.Baseline * 2;
        var latencyWorsened = latency.Current > latency.Baseline * 1.5;
        var latencyMessage = latencyWorsened
            ? string.Format(CultureInfo.CurrentCulture, LatencyIncreaseFormat, latency.Baseline, latency.Current)
            : string.Empty;
        if (errorsWorsened)
        {
            var message = string.Format(CultureInfo.CurrentCulture, ErrorRateIncreaseFormat, error.Baseline, error.Current);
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
                string.Format(CultureInfo.CurrentCulture, MissingOrZeroDaysFormat, missing + zero, windowLength),
                MissingOrZeroDaysMetric, missing + zero, null);

        var traffic = summary.RequestsPerDay;
        if (traffic.Current < traffic.Baseline * .5)
            yield return new(service, TrafficDrop,
                string.Format(CultureInfo.CurrentCulture, TrafficDropFormat, traffic.Baseline, traffic.Current),
                RequestsMetric, traffic.Current, traffic.Baseline);
    }
    #endregion
}
