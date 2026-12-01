using OpsDashboard.Domain;

namespace OpsDashboard.Application;

internal static class UsageMetrics
{
    #region Internal Methods
    internal static DateOnly? Latest(UsageRecord[] rows) => rows.Length == 0 ? null : rows.Max(row => row.Date);
    internal static DateOnly AtLeast(DateOnly first, DateOnly second) => first > second ? first : second;
    internal static DateOnly DaysBefore(DateOnly date, int count) =>
        DateOnly.FromDayNumber(Math.Max(0, date.DayNumber - count));
    internal static DateOnly WindowStart(UsageFilter filter, UsageRecord[] rows, DateOnly end, int windowDays) =>
        AtLeast(filter.From ?? rows.Min(row => row.Date), DaysBefore(end, windowDays - 1));

    internal static Summary Compare(UsageRecord[] rows, DateOnly? end, CalculationSettings calculations)
    {
        var currentOffset = calculations.CurrentWindowDays - 1;
        var current = end is { } date ? rows.Where(row => row.Date >= DaysBefore(date, currentOffset)).ToArray() : [];
        var baseline = end is { } last ? rows.Where(row => row.Date < DaysBefore(last, currentOffset) &&
            row.Date >= DaysBefore(last, currentOffset + calculations.BaselineWindowDays)).ToArray() : [];
        Kpi CompareMetric(Metric metric) => Kpi.Compare(Value(current, metric), Value(baseline, metric));
        return new(CompareMetric(Metric.Requests), CompareMetric(Metric.ErrorRate),
            CompareMetric(Metric.P95), CompareMetric(Metric.Cost));
    }

    internal static Point[] Series(UsageRecord[] rows, DateOnly start, DateOnly end, Metric metric)
    {
        var byDate = rows.ToLookup(row => row.Date);
        return Enumerable.Range(start.DayNumber, end.DayNumber - start.DayNumber + 1)
            .Select(DateOnly.FromDayNumber).Select(date => new Point(date, Value(byDate[date].ToArray(), metric))).ToArray();
    }
    #endregion

    #region Private Methods
    private static double? Value(UsageRecord[] rows, Metric metric)
    {
        var valid = rows.Where(row => row.HasValidCounts);
        return metric switch
        {
            Metric.ErrorRate => valid.Sum(row => (double)row.Requests) is > 0 and var requests
                ? valid.Sum(row => (double)row.Errors) / requests * 100 : null,
            Metric.P95 => rows.Average(row => row.P95Ms),
            Metric.Requests => valid.GroupBy(row => row.Date)
                .Average(day => (double?)day.Sum(row => (double)row.Requests)),
            Metric.Cost => rows.Where(row => row.CostUsd.HasValue).GroupBy(row => row.Date)
                .Average(day => (double?)day.Sum(row => row.CostUsd)),
            _ => throw new ArgumentOutOfRangeException(nameof(metric))
        };
    }
    #endregion
}
