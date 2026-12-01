namespace OpsDashboard.Application;

public sealed record DataIssue(DateOnly Date, string Service, string Region,
    UsageDataIssueType IssueType, string Action, string Detail);
