namespace OpsDashboard.Application;

public interface IUsageCleaner
{
    CleaningResult Clean(IEnumerable<RawUsage> input);
}
