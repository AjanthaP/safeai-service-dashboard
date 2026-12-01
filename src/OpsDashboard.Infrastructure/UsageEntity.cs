using OpsDashboard.Domain;

namespace OpsDashboard.Infrastructure;

internal sealed class UsageEntity
{
    #region Constants
    internal const string DefaultPeriodType = "daily";
    #endregion

    #region Properties
    public int Id { get; set; }
    public required Service Service { get; init; }
    public required Region Region { get; init; }
    public DateOnly Date { get; init; }
    public string PeriodType { get; init; } = DefaultPeriodType;
    public long Requests { get; init; }
    public long Errors { get; init; }
    public double? P95Ms { get; init; }
    public decimal? CostUsd { get; init; }
    #endregion
}
