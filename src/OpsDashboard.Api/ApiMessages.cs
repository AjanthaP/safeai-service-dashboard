namespace OpsDashboard.Api;

internal static class ApiMessages
{
    #region Constants
    internal const string TooManyRequestsTitle = "Too many requests";
    internal const string TooManyRequestsDetail = "Try again after the rate limit window resets.";
    internal const string InvalidTrendMetric = "metric must be errorRate, p95, requests, or cost.";
    internal const string InvalidFilterDateFormat = "{0} must be a valid date in YYYY-MM-DD format.";
    internal const string InvalidDateRange = "from must be on or before to.";
    #endregion
}
