using OpsDashboard.Application;
using OpsDashboard.Infrastructure;
using Xunit;

namespace OpsDashboard.Tests;

public sealed class CleaningTests
{
    private static readonly DateOnly Day = new(2026, 10, 12);
    private static readonly RawUsage Row = new(Day, "payments-api", "ap-south-1", 100, 2, 190, 8.5m);

    [Theory]
    [InlineData(" ", "ap-south-1")]
    [InlineData("payments-api", " ")]
    public void RejectsBlankServiceOrRegion(string service, string region)
    {
        Assert.Throws<ArgumentException>(() => cleaner.Clean([Row with { Service = service, Region = region }]));
    }
    private readonly UsageCleaner cleaner = new(TestSettings.Calculations);

    [Fact]
    public void NormalizesServiceName()
    {
        var result = cleaner.Clean([Row with { Service = " Payments-API " }]);
        Assert.Equal("payments-api", Assert.Single(result.Records).Service.Name);
    }

    [Fact]
    public void IdenticalRowsAreDeduplicated()
    {
        var result = cleaner.Clean([Row, Row]);
        Assert.Single(result.Records);
        Assert.Equal(UsageDataIssueType.ExactDuplicate, Assert.Single(result.Issues).IssueType);
    }

    [Fact]
    public void ConflictsKeepFirstWithoutSumming()
    {
        var result = cleaner.Clean([Row, Row with { Requests = 250, Errors = 7, CostUsd = 6m }]);
        var clean = Assert.Single(result.Records);
        Assert.Equal(100, clean.Requests);
        Assert.Equal(2, clean.Errors);
        Assert.Equal(8.5m, clean.CostUsd);
        Assert.Equal(UsageDataIssueType.ConflictingRow, Assert.Single(result.Issues).IssueType);
    }

    [Fact]
    public void NormalizedCollisionWithOnePlausibleMissingServiceIsRelabelled()
    {
        var gateway = Row with { Service = "web-gateway", Requests = 535, Date = Day.AddDays(-1) };
        var mislabelled = Row with { Service = "Payments-API", Requests = 580 };
        var result = cleaner.Clean([gateway, Row, mislabelled]);
        Assert.Contains(result.Records, row => row.Date == Day && row.Service.Name == "web-gateway" && row.Requests == 580);
        Assert.Equal(UsageDataIssueType.MislabelledService, Assert.Single(result.Issues).IssueType);
    }

    [Fact]
    public void AmbiguousCollisionKeepsFirst()
    {
        var result = cleaner.Clean([Row, Row with { Service = "Payments-API", Requests = 140 },
            Row with { Service = "other", Date = Day.AddDays(-1) },
            Row with { Service = "another", Date = Day.AddDays(-1) }]);
        Assert.Equal(100, Assert.Single(result.Records, row => row.Date == Day).Requests);
        Assert.Equal(UsageDataIssueType.ConflictingRow, Assert.Single(result.Issues).IssueType);
    }

    [Fact]
    public void NullLatencyKeepsCounts()
    {
        var result = cleaner.Clean([Row with { P95Ms = null }]);
        var clean = Assert.Single(result.Records);
        Assert.Null(clean.P95Ms);
        Assert.Equal(100, clean.Requests);
        Assert.Equal(UsageDataIssueType.NullP95, Assert.Single(result.Issues).IssueType);
    }

    [Fact]
    public void NegativeCostIsExcluded()
    {
        var result = cleaner.Clean([Row with { CostUsd = -130.28m }]);
        Assert.Null(Assert.Single(result.Records).CostUsd);
        Assert.Equal(UsageDataIssueType.NegativeCost, Assert.Single(result.Issues).IssueType);
    }

    [Theory]
    [InlineData(100, 101)]
    [InlineData(-1, 0)]
    [InlineData(100, -1)]
    public void InvalidCountsKeepOtherMetrics(int requests, int errors)
    {
        var result = cleaner.Clean([Row with { Requests = requests, Errors = errors }]);
        var clean = Assert.Single(result.Records);
        Assert.False(clean.HasValidCounts);
        Assert.Equal(8.5m, clean.CostUsd);
        Assert.Equal(UsageDataIssueType.InvalidCounts, Assert.Single(result.Issues).IssueType);
    }

    [Fact]
    public void IntegerCostRetainsValueAndIsLogged()
    {
        var result = cleaner.Clean([Row with { CostUsd = 8m, IntegerCost = true }]);
        Assert.Equal(8m, Assert.Single(result.Records).CostUsd);
        Assert.Equal(UsageDataIssueType.IntegerCost, Assert.Single(result.Issues).IssueType);
    }

    [Fact]
    public void MissingDaysRemainMissing()
    {
        var result = cleaner.Clean([Row, Row with { Date = Day.AddDays(2) }]);
        Assert.Equal(2, result.Records.Count);
        Assert.DoesNotContain(result.Records, row => row.Date == Day.AddDays(1));
    }

    [Fact]
    public async Task CleansTheSuppliedDataset()
    {
        await using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "data", "service-usage.json"));
        var result = cleaner.Clean(await UsageSeedReader.Read(stream));
        Assert.Equal(240, result.Records.Count);
        Assert.Single(result.Records, row => row.Service.Name == "payments-api" && row.Date == Day);
        var oct19 = new DateOnly(2026, 10, 19);
        Assert.Equal(588035, Assert.Single(result.Records, row => row.Service.Name == "web-gateway" && row.Date == oct19).Requests);
        Assert.Single(result.Records, row => row.Service.Name == "payments-api" && row.Date == oct19);
        var cost = Assert.Single(result.Records, row => row.Service.Name == "search" && row.Date.Day == 9);
        Assert.Null(cost.CostUsd);
        Assert.Contains(result.Issues, issue => issue.IssueType == UsageDataIssueType.NegativeCost && issue.Date == cost.Date);
        Assert.Null(Assert.Single(result.Records, row => row.Service.Name == "media-resize" && row.Date.Day == 5).P95Ms);
        Assert.Null(Assert.Single(result.Records, row => row.Service.Name == "auth-api" && row.Date.Day == 15).P95Ms);
        Assert.Equal(3, result.Issues.Count(issue => issue.IssueType == UsageDataIssueType.IntegerCost));
    }
}
