# Build plan

The dashboard gives an operations lead the latest seven days of requests per day, error rate, p95 latency, and cost per day, compared with up to 23 preceding days. Put alerts directly beneath the filters. Show the daily series and the per-service metrics below the KPIs.

## Application layout

- Domain defines services, regions, usage rows, and data issues.
- Application cleans data and computes metrics and alerts.
- Infrastructure seeds and queries SQLite through EF Core.
- API binds filters, returns JSON, and serves the React build.
- The xUnit project verifies cleaning and alert behavior. The Docker image runs the API and SPA together.

SQLite uses four tables: regions, services, usage, and data_issues_log. The usage key is service, region, period type, and date. Seed rows and issue records in a single transaction.

| GET path under /api/v1 | Data |
|---|---|
| health | Service status |
| services, regions, date-range | Filter choices and date bounds |
| summary | Four KPIs and relative deltas |
| alerts | Reliability and traffic changes |
| trend | Daily metric values with gaps |
| service-health | Service metrics, status, and sparkline |
| data-issues | Cleaning audit entries |
| usage | Clean usage rows |

## Cleaning decisions

| Condition | Handling |
|---|---|
| Different capitalization or surrounding whitespace | Normalize service names before matching |
| Exact duplicate | Keep one and log the duplicate |
| Normalized name collision with one plausible missing service | Relabel when traffic is within 0.5–2× that service's median |
| Other key conflict | Keep the first and log the discarded conflict |
| Missing p95 | Retain other measures and skip the latency value |
| Negative cost | Retain other measures and exclude the cost |
| Integer cost | Read as decimal and log the original representation |
| Invalid counts | Retain other measures and exclude counts from traffic and error calculations |
| Weekend dip | Use comparable daily averages and rates |
| Missing day | Preserve a gap and check the recent period for a traffic alert |
