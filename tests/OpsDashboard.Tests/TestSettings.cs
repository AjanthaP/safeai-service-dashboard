using OpsDashboard.Application;

namespace OpsDashboard.Tests;

internal static class TestSettings
{
    internal static CalculationSettings Calculations { get; } = new()
    {
        CurrentWindowDays = 7,
        BaselineWindowDays = 23,
        SparklineWindowDays = 14,
        MinimumErrorRatePct = 1,
        ErrorRateMultiplier = 2,
        LatencyMultiplier = 1.5,
        TrafficDropRatio = 0.5,
        RelabelMinimumTrafficRatio = 0.5,
        RelabelMaximumTrafficRatio = 2
    };
}
