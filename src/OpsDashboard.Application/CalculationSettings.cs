using System.ComponentModel.DataAnnotations;

namespace OpsDashboard.Application;

public sealed record CalculationSettings
{
    #region Constants
    public const string SectionName = "Calculations";
    private const int CalendarDays = 3_652_059;
    #endregion

    #region Properties
    [Range(1, CalendarDays)] public int CurrentWindowDays { get; init; }
    [Range(1, CalendarDays)] public int BaselineWindowDays { get; init; }
    [Range(1, CalendarDays)] public int SparklineWindowDays { get; init; }
    [Range(0, 100)] public double MinimumErrorRatePct { get; init; } = double.NaN;
    [Range(1d, double.MaxValue)] public double ErrorRateMultiplier { get; init; }
    [Range(1d, double.MaxValue)] public double LatencyMultiplier { get; init; }
    [Range(double.Epsilon, 1d)] public double TrafficDropRatio { get; init; }
    [Range(double.Epsilon, 1d)] public double RelabelMinimumTrafficRatio { get; init; }
    [Range(1d, double.MaxValue)] public double RelabelMaximumTrafficRatio { get; init; }
    #endregion
}
