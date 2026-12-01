using System.Globalization;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using OpsDashboard.Api;
using OpsDashboard.Application;
using OpsDashboard.Infrastructure;
using Serilog;
using Serilog.Formatting.Json;

var builder = WebApplication.CreateBuilder(args);
if (int.TryParse(builder.Configuration["PORT"], out var port))
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
else if (string.IsNullOrEmpty(builder.Configuration["urls"]))
    builder.WebHost.UseUrls("http://0.0.0.0:8080");

builder.Host.UseSerilog((_, log) => log.Enrich.FromLogContext()
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", Serilog.Events.LogEventLevel.Warning)
    .WriteTo.Console(new JsonFormatter(renderMessage: true)));
var calculations = builder.Configuration.GetRequiredSection(CalculationSettings.SectionName).Get<CalculationSettings>()
    ?? throw new InvalidOperationException("Calculation settings are missing.");
builder.Services.AddApplication(calculations).AddInfrastructure(builder.Configuration);
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("api", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 100, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
        }));
    options.OnRejected = (context, _) => new ValueTask(Results.Problem(
        title: ApiMessages.TooManyRequestsTitle, statusCode: 429, detail: ApiMessages.TooManyRequestsDetail)
        .ExecuteAsync(context.HttpContext));
});

var app = builder.Build();
app.Use(async (context, next) =>
{
    using (Serilog.Context.LogContext.PushProperty("RequestId", context.TraceIdentifier))
        await next(context);
});
app.UseSerilogRequestLogging();
app.UseExceptionHandler();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRateLimiter();

var api = app.MapGroup("/api/v1").RequireRateLimiting("api");
api.MapGet("/health", () => new { status = "ok" });
api.MapGet("/services", (HttpRequest request, ILookupService service, CancellationToken token) =>
    Filter(request, filter => service.Services(filter, token)));
api.MapGet("/regions", (HttpRequest request, ILookupService service, CancellationToken token) =>
    Filter(request, filter => service.Regions(filter, token)));
api.MapGet("/date-range", (HttpRequest request, ILookupService service, CancellationToken token) =>
    Filter(request, filter => service.Range(filter, token)));
api.MapGet("/summary", (HttpRequest request, IDashboardService service, CancellationToken token) =>
    Filter(request, filter => service.Summary(filter, token)));
api.MapGet("/alerts", (HttpRequest request, IAlertService service, CancellationToken token) =>
    Filter(request, filter => service.Alerts(filter, token)));
api.MapGet("/service-health", (HttpRequest request, IDashboardService service, CancellationToken token) =>
    Filter(request, filter => service.Health(filter, token)));
api.MapGet("/data-issues", (HttpRequest request, IDataIssueService service, CancellationToken token) =>
    Filter(request, filter => service.Issues(filter, token)));
api.MapGet("/usage", (HttpRequest request, IUsageRepository repository, CancellationToken token) =>
    Filter(request, async filter => (await repository.Usage(filter, token)).Select(row => new
    {
        Service = row.Service.Name, Region = row.Region.Code, row.Date,
        row.Requests, row.Errors, row.P95Ms, row.CostUsd, row.HasValidCounts
    }).ToArray()));
api.MapGet("/trend", async (HttpRequest request, IDashboardService service, CancellationToken token) =>
{
    var metric = request.Query["metric"].ToString() switch
    {
        "" or "errorRate" => Metric.ErrorRate,
        "p95" => Metric.P95,
        "requests" => Metric.Requests,
        "cost" => Metric.Cost,
        _ => (Metric?)null
    };
    return metric is null
        ? Results.Problem(statusCode: 400, detail: ApiMessages.InvalidTrendMetric)
        : await Filter(request, filter => service.Trend(filter, metric.Value, token));
});

app.Map("/api/{**path}", () => Results.Problem(statusCode: 404)).RequireRateLimiting("api");
app.MapFallbackToFile("index.html");
app.Run();

static async Task<IResult> Filter<T>(HttpRequest request, Func<UsageFilter, Task<T>> handler)
{
    string? Read(string key) => request.Query[key].ToString().Trim() is { Length: > 0 } value ? value : null;
    DateOnly? Parse(string key)
    {
        var value = Read(key);
        if (value is null) return null;
        if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return date;
        throw new FormatException(string.Format(CultureInfo.CurrentCulture, ApiMessages.InvalidFilterDateFormat, key));
    }

    DateOnly? from;
    DateOnly? to;
    try
    {
        from = Parse("from");
        to = Parse("to");
    }
    catch (FormatException error)
    {
        return Results.Problem(statusCode: 400, detail: error.Message);
    }
    if (from > to) return Results.Problem(statusCode: 400, detail: ApiMessages.InvalidDateRange);
    return Results.Ok(await handler(new(Read("service"), Read("region"), from, to, Read("q"))));
}
