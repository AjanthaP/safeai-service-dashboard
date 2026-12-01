using System.Globalization;
using OpsDashboard.Domain;

namespace OpsDashboard.Application;

#region Records
public sealed record RawUsage(DateOnly Date, string Service, string Region, long Requests,
    long Errors, double? P95Ms, decimal? CostUsd, bool IntegerCost = false);
public sealed record CleaningResult(IReadOnlyList<UsageRecord> Records, IReadOnlyList<DataIssue> Issues);
#endregion

public sealed class UsageCleaner(CalculationSettings calculations) : IUsageCleaner
{
    #region Constants
    private const string DuplicateAction = "Dropped copy";
    private const string DuplicateDetail = "All usage fields matched an earlier row.";
    private const string ConflictingRowAction = "Kept first row";
    private const string ConflictingRowDetail = "The later row could not be assigned to a unique missing service with comparable traffic.";
    private const string RelabelledServiceActionFormat = "Relabelled to {0}";
    private const string RelabelledServiceDetail = "A unique missing service in the region matched the traffic profile.";
    private const string NullP95Action = "Excluded from latency";
    private const string NullP95Detail = "Kept the row for other metrics.";
    private const string NegativeCostAction = "Excluded from cost";
    private const string NegativeCostDetailFormat = "Reported cost was {0} USD.";
    private const string InvalidCountsAction = "Excluded from traffic and error rate";
    private const string InvalidCountsDetail = "Counts were negative or errors exceeded requests.";
    private const string IntegerCostAction = "Stored as decimal";
    private const string IntegerCostDetail = "Cost was supplied as an integer.";
    #endregion

    #region Public Methods
    public CleaningResult Clean(IEnumerable<RawUsage> input)
    {
        var issues = new List<DataIssue>();
        var unique = new List<(RawUsage Row, bool NameChanged)>();
        var fingerprints = new HashSet<RawUsage>();
        foreach (var raw in input)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(raw.Service);
            ArgumentException.ThrowIfNullOrWhiteSpace(raw.Region);
            var row = raw with { Service = raw.Service.Trim().ToLowerInvariant(), Region = raw.Region.Trim() };
            if (fingerprints.Add(row with { IntegerCost = false }))
                unique.Add((row, raw.Service != row.Service));
            else
                issues.Add(Issue(row, UsageDataIssueType.ExactDuplicate, DuplicateAction, DuplicateDetail));
        }

        var rows = unique.Select(entry => entry.Row).ToArray();
        var profiles = rows.GroupBy(row => (row.Region, row.Service))
            .ToDictionary(group => group.Key, group => Median(group.Where(row => row.Requests > 0)
                .Select(row => row.Requests).Order().ToArray()));
        var occupied = rows.Select(row => (row.Date, row.Service, row.Region)).ToHashSet();
        var retained = new HashSet<(DateOnly, string, string)>();
        var records = new List<UsageRecord>();
        foreach (var (original, nameChanged) in unique)
        {
            var row = original;
            var key = (row.Date, row.Service, row.Region);
            if (!retained.Add(key))
            {
                var candidates = profiles.Where(profile => nameChanged && profile.Key.Region == row.Region &&
                    !occupied.Contains((row.Date, profile.Key.Service, row.Region)) &&
                    !retained.Contains((row.Date, profile.Key.Service, row.Region))).ToArray();
                if (candidates.Length != 1 || candidates[0].Value <= 0 ||
                    row.Requests < candidates[0].Value * calculations.RelabelMinimumTrafficRatio ||
                    row.Requests > candidates[0].Value * calculations.RelabelMaximumTrafficRatio)
                {
                    issues.Add(Issue(row, UsageDataIssueType.ConflictingRow, ConflictingRowAction, ConflictingRowDetail));
                    continue;
                }

                var service = candidates[0].Key.Service;
                issues.Add(Issue(row, UsageDataIssueType.MislabelledService,
                    string.Format(CultureInfo.CurrentCulture, RelabelledServiceActionFormat, service), RelabelledServiceDetail));
                row = row with { Service = service };
                retained.Add((row.Date, row.Service, row.Region));
            }

            if (row.P95Ms is null)
                issues.Add(Issue(row, UsageDataIssueType.NullP95, NullP95Action, NullP95Detail));
            if (row.CostUsd < 0)
            {
                issues.Add(Issue(row, UsageDataIssueType.NegativeCost, NegativeCostAction,
                    string.Format(CultureInfo.CurrentCulture, NegativeCostDetailFormat, row.CostUsd)));
                row = row with { CostUsd = null };
            }
            if (row.Requests < 0 || row.Errors < 0 || row.Errors > row.Requests)
                issues.Add(Issue(row, UsageDataIssueType.InvalidCounts, InvalidCountsAction, InvalidCountsDetail));
            if (row.IntegerCost && row.CostUsd.HasValue)
                issues.Add(Issue(row, UsageDataIssueType.IntegerCost, IntegerCostAction, IntegerCostDetail));
            records.Add(new(new Service(0, row.Service), new Region(0, row.Region), row.Date,
                row.Requests, row.Errors, row.P95Ms, row.CostUsd));
        }
        return new(records, issues);
    }
    #endregion

    #region Private Methods
    private static double Median(long[] values) => values.Length == 0 ? 0 :
        (values[(values.Length - 1) / 2] / 2d + values[values.Length / 2] / 2d);

    private static DataIssue Issue(RawUsage row, UsageDataIssueType type, string action, string detail) =>
        new(row.Date, row.Service, row.Region, type, action, detail);
    #endregion
}
