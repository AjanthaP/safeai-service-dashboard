using OpsDashboard.Application;
using OpsDashboard.Domain;
using Xunit;

namespace OpsDashboard.Tests;

public sealed class DashboardTests
{
    private static readonly DateOnly Start = new(2026, 10, 1);
    private static readonly UsageFilter All = new(null, null, null, null, null);

    [Theory]
    [InlineData(30, 100, true)]
    [InlineData(10, 100, false)]
    [InlineData(3, 200, true)]
    [InlineData(3, 150, false)]
    public async Task WorseningUsesStrictThresholds(int errors, int latency, bool expected)
    {
        var rows = Days().Select((row, index) => index >= 7 ? row with { Errors = errors, P95Ms = latency } : row);
        Assert.Equal(expected, (await Evaluate(rows)).Any(alert => alert.Kind == "worsening"));
    }

    [Fact]
    public async Task AWeeklyWeekendDipDoesNotTriggerTrafficDrop()
    {
        var rows = Days().Select(row => row.Date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday
            ? row with { Requests = 600 } : row);
        Assert.Empty(await Evaluate(rows));
    }

    [Fact]
    public async Task MissingAndZeroDaysTriggerMayBeDown()
    {
        var rows = Days().Where(row => row.Date != Start.AddDays(8))
            .Select(row => row.Date == Start.AddDays(9) ? row with { Requests = 0, Errors = 0 } : row);
        Assert.Equal(2d, Assert.Single(await Evaluate(rows), alert => alert.Kind == "possiblyDown").Current);
    }

    [Fact]
    public async Task TrafficDropRequiresLessThanHalfTheBaseline()
    {
        var rows = Days().Select((row, index) => index >= 7 ? row with { Requests = 499, Errors = 1 } : row);
        Assert.Equal("trafficDrop", Assert.Single(await Evaluate(rows)).Kind);
        rows = rows.Select((row, index) => index >= 7 ? row with { Requests = 500 } : row);
        Assert.Empty(await Evaluate(rows));
    }

    [Fact]
    public async Task TrendRetainsMissingDaysAndNullLatency()
    {
        var rows = Days().Where(row => row.Date != Start.AddDays(3))
            .Select(row => row.Date == Start.AddDays(4) ? row with { P95Ms = null } : row);
        var points = await new DashboardService(new MemoryRepository(rows), TestSettings.Calculations)
            .Trend(All, Metric.P95, default);
        Assert.Equal(14, points.Length);
        Assert.Null(points[3].Value);
        Assert.Null(points[4].Value);
    }

    [Fact]
    public async Task AnEmptyFilterReturnsNullKpis()
    {
        var summary = await new DashboardService(new MemoryRepository(Days()), TestSettings.Calculations)
            .Summary(All with { Service = "missing" }, default);
        Assert.Equal(new Kpi(null, null, null), summary.RequestsPerDay);
    }

    [Fact]
    public async Task DaysOutsideAShortSelectedRangeDoNotTriggerMayBeDown()
    {
        var service = new AlertService(new MemoryRepository(Days()), TestSettings.Calculations);
        Assert.Empty(await service.Alerts(All with { From = Start.AddDays(11) }, default));
    }

    [Fact]
    public async Task HealthAndAlertsUseConfiguredWindowsAndThresholds()
    {
        var settings = TestSettings.Calculations with
        {
            CurrentWindowDays = 1, BaselineWindowDays = 2, SparklineWindowDays = 3, TrafficDropRatio = 0.8
        };
        var rows = Days().Select((row, index) => index switch
        {
            13 => row with { Requests = 600 },
            <= 10 => row with { Requests = 100 },
            _ => row
        });
        var repository = new MemoryRepository(rows);
        var health = Assert.Single(await new DashboardService(repository, settings).Health(All, default));
        Assert.Equal(600d, health.Metrics.RequestsPerDay.Current);
        Assert.Equal(1000d, health.Metrics.RequestsPerDay.Baseline);
        Assert.Equal(3, health.Sparkline.Length);
        Assert.Equal("trafficDrop", health.Status);
        Assert.Equal(health.Status, Assert.Single(await new AlertService(repository, settings).Alerts(All, default)).Kind);
    }

    private static IEnumerable<UsageRecord> Days() => Enumerable.Range(0, 14)
        .Select(index => new UsageRecord(new Service(1, "search"), new Region(1, "region"),
            Start.AddDays(index), 1000, 5, 100, 10));

    private static Task<Alert[]> Evaluate(IEnumerable<UsageRecord> rows) =>
        new AlertService(new MemoryRepository(rows), TestSettings.Calculations).Alerts(All, default);

    private sealed class MemoryRepository(IEnumerable<UsageRecord> rows) : IUsageRepository
    {
        public Task<UsageRecord[]> Usage(UsageFilter filter, CancellationToken token) =>
            Task.FromResult(rows.Where(row => filter.Matches(row.Service.Name, row.Region.Code, row.Date)).ToArray());
        public Task<DataIssue[]> Issues(UsageFilter filter, CancellationToken token) => Task.FromResult<DataIssue[]>([]);
    }
}
