namespace OpsDashboard.Domain;

public sealed record UsageRecord(Service Service, Region Region, DateOnly Date, long Requests,
    long Errors, double? P95Ms, decimal? CostUsd)
{
    #region Properties
    public Service Service { get; } = Service ?? throw new ArgumentNullException(nameof(Service));
    public Region Region { get; } = Region ?? throw new ArgumentNullException(nameof(Region));
    public bool HasValidCounts => Requests >= 0 && Errors >= 0 && Errors <= Requests;
    #endregion
}
