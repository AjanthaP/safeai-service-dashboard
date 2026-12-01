using Microsoft.EntityFrameworkCore;
using OpsDashboard.Application;
using OpsDashboard.Domain;

namespace OpsDashboard.Infrastructure;

internal sealed class UsageDatabase(DbContextOptions<UsageDatabase> options) : DbContext(options)
{
    public DbSet<Service> Services => Set<Service>();
    public DbSet<Region> Regions => Set<Region>();
    public DbSet<UsageEntity> Usage => Set<UsageEntity>();
    public DbSet<DataIssue> Issues => Set<DataIssue>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Service>(table =>
        {
            table.ToTable("services");
            table.Property(row => row.Id).HasColumnName("id");
            table.Property(row => row.Name).HasColumnName("name");
            table.HasIndex(row => row.Name).IsUnique();
        });
        model.Entity<Region>(table =>
        {
            table.ToTable("regions");
            table.Property(row => row.Id).HasColumnName("id");
            table.Property(row => row.Code).HasColumnName("code");
            table.HasIndex(row => row.Code).IsUnique();
        });
        model.Entity<UsageEntity>(table =>
        {
            table.ToTable("usage");
            table.Property(row => row.Id).HasColumnName("id");
            table.HasOne(row => row.Service).WithMany().HasForeignKey("service_id").IsRequired();
            table.HasOne(row => row.Region).WithMany().HasForeignKey("region_id").IsRequired();
            table.Property(row => row.Date).HasColumnName("period_start");
            table.Property(row => row.PeriodType).HasColumnName("period_type").HasDefaultValue(UsageEntity.DefaultPeriodType);
            table.Property(row => row.Requests).HasColumnName("requests");
            table.Property(row => row.Errors).HasColumnName("errors");
            table.Property(row => row.P95Ms).HasColumnName("p95_ms");
            table.Property(row => row.CostUsd).HasColumnName("cost_usd");
            table.HasIndex("service_id", "region_id", nameof(UsageEntity.PeriodType), nameof(UsageEntity.Date)).IsUnique();
        });
        model.Entity<DataIssue>(table =>
        {
            table.ToTable("data_issues_log");
            table.Property<int>("id");
            table.HasKey("id");
            table.Property(row => row.Date).HasColumnName("date");
            table.Property(row => row.Service).HasColumnName("service");
            table.Property(row => row.Region).HasColumnName("region");
            table.Property(row => row.IssueType).HasColumnName("issue_type").HasConversion<string>();
            table.Property(row => row.Action).HasColumnName("action");
            table.Property(row => row.Detail).HasColumnName("detail");
        });
    }
}

internal sealed class UsageRepository(UsageDatabase database) : IUsageRepository
{
    public async Task<UsageRecord[]> Usage(UsageFilter filter, CancellationToken token)
    {
        var query = database.Usage
            .AsNoTracking()
            .Where(row => row.PeriodType == UsageEntity.DefaultPeriodType);
        if (filter.From is { } from) query = query.Where(row => row.Date >= from);
        if (filter.To is { } to) query = query.Where(row => row.Date <= to);

        var rows = await query
            .OrderBy(row => row.Date)
            .ThenBy(row => row.Service.Name)
            .ThenBy(row => row.Region.Code)
            .Select(row => new UsageRecord(row.Service, row.Region, row.Date,
                row.Requests, row.Errors, row.P95Ms, row.CostUsd)).ToArrayAsync(token);

        return rows.Where(row => filter.Matches(row.Service.Name, row.Region.Code, row.Date)).ToArray();
    }

    public async Task<DataIssue[]> Issues(UsageFilter filter, CancellationToken token)
    {
        var rows = await database.Issues
            .AsNoTracking()
            .OrderBy(row => row.Date)
            .ThenBy(row => EF.Property<int>(row, "id")).ToArrayAsync(token);

        return rows.Where(row => filter.Matches(row.Service, row.Region, row.Date)).ToArray();
    }
}
