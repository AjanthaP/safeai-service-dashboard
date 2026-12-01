namespace OpsDashboard.Application;

internal static class ApplicationMessages
{
    internal static class Alerts
    {
        internal const string LatencyIncreaseFormat = "p95 latency rose from {0:0} ms to {1:0} ms.";
        internal const string ErrorRateIncreaseFormat = "Error rate rose from {0:0.00}% to {1:0.00}%.";
        internal const string MissingOrZeroDaysFormat = "{0} of the last {1} days had missing data or zero requests.";
        internal const string TrafficDropFormat = "Requests per day fell from {0:N0} to {1:N0}.";
    }

    internal static class DataIssues
    {
        internal const string DuplicateAction = "Dropped copy";
        internal const string DuplicateDetail = "All usage fields matched an earlier row.";
        internal const string ConflictingRowAction = "Kept first row";
        internal const string ConflictingRowDetail = "The later row could not be assigned to a unique missing service with comparable traffic.";
        internal const string RelabelledServiceActionFormat = "Relabelled to {0}";
        internal const string RelabelledServiceDetail = "A unique missing service in the region matched the traffic profile.";
        internal const string NullP95Action = "Excluded from latency";
        internal const string NullP95Detail = "Kept the row for other metrics.";
        internal const string NegativeCostAction = "Excluded from cost";
        internal const string NegativeCostDetailFormat = "Reported cost was {0} USD.";
        internal const string InvalidCountsAction = "Excluded from traffic and error rate";
        internal const string InvalidCountsDetail = "Counts were negative or errors exceeded requests.";
        internal const string IntegerCostAction = "Stored as decimal";
        internal const string IntegerCostDetail = "Cost was supplied as an integer.";
    }
}
