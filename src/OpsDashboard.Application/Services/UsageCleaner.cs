using System.Globalization;
using OpsDashboard.Domain;
using DataIssueMessages = OpsDashboard.Application.ApplicationMessages.DataIssues;

namespace OpsDashboard.Application;

#region Records
public sealed record RawUsage(DateOnly Date, string Service, string Region, long Requests,
    long Errors, double? P95Ms, decimal? CostUsd, bool IntegerCost = false);
public sealed record CleaningResult(IReadOnlyList<UsageRecord> Records, IReadOnlyList<DataIssue> Issues);
#endregion

public sealed class UsageCleaner(CalculationSettings calculations) : IUsageCleaner
{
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
                issues.Add(Issue(row, UsageDataIssueType.ExactDuplicate, DataIssueMessages.DuplicateAction, DataIssueMessages.DuplicateDetail));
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
                    issues.Add(Issue(row, UsageDataIssueType.ConflictingRow, DataIssueMessages.ConflictingRowAction, DataIssueMessages.ConflictingRowDetail));
                    continue;
                }

                var service = candidates[0].Key.Service;
                issues.Add(Issue(row, UsageDataIssueType.MislabelledService,
                    string.Format(CultureInfo.CurrentCulture, DataIssueMessages.RelabelledServiceActionFormat, service), DataIssueMessages.RelabelledServiceDetail));
                row = row with { Service = service };
                retained.Add((row.Date, row.Service, row.Region));
            }

            if (row.P95Ms is null)
                issues.Add(Issue(row, UsageDataIssueType.NullP95, DataIssueMessages.NullP95Action, DataIssueMessages.NullP95Detail));
            if (row.CostUsd < 0)
            {
                issues.Add(Issue(row, UsageDataIssueType.NegativeCost, DataIssueMessages.NegativeCostAction,
                    string.Format(CultureInfo.CurrentCulture, DataIssueMessages.NegativeCostDetailFormat, row.CostUsd)));
                row = row with { CostUsd = null };
            }
            if (row.Requests < 0 || row.Errors < 0 || row.Errors > row.Requests)
                issues.Add(Issue(row, UsageDataIssueType.InvalidCounts, DataIssueMessages.InvalidCountsAction, DataIssueMessages.InvalidCountsDetail));
            if (row.IntegerCost && row.CostUsd.HasValue)
                issues.Add(Issue(row, UsageDataIssueType.IntegerCost, DataIssueMessages.IntegerCostAction, DataIssueMessages.IntegerCostDetail));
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
