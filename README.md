# SafeAI Service Operations

A dashboard for reviewing reliability, traffic, and cost in a morning check-in. It highlights services that need attention, compares recent performance with a baseline, and records the data corrections behind the numbers.

## Run

```sh
docker build -t ops-dashboard . && docker run --rm -p 8080:8080 ops-dashboard
```

Open [the dashboard](http://localhost:8080). The container runs as a non-root user and reads the port from `PORT` when set.

For local development, use .NET 8 and Node.js 20 or newer. Start the API from the repository root and the frontend from a second terminal.

```sh
dotnet run --project src/OpsDashboard.Api --urls http://localhost:5000
```

```sh
cd web
npm ci
npm run dev
```

Open [the Vite dev server](http://localhost:5173). Run `dotnet test OpsDashboard.sln` for backend tests and `npm run build` from `web` for the frontend production build. The Makefile provides `make run`, `make dev` and `make test`.

## Reading the dashboard

By default, the four KPIs compare the latest seven calendar days in the filtered data with up to 23 preceding days. Requests and cost use daily totals averaged over observed days. Error rate weights by requests, and p95 is the mean of available daily p95 measurements. The service table defaults to a 14-day error rate sparkline. Select a service in the table or an alert to focus the dashboard. Filters are stored in the URL.

Change the windows, alert thresholds, and service-relabel traffic bounds in the `Calculations` section of [appsettings.json](src/OpsDashboard.Api/appsettings.json). Settings are read at startup. For Cloud Run, set environment variables such as `Calculations__CurrentWindowDays` on the service to override individual values.

| Alert | Default threshold |
|---|---|
| Worsening | Error rate above 1% and more than 2× baseline, or mean daily p95 more than 1.5× baseline |
| May be down | A missing or zero-request day in the latest seven days |
| Traffic drop | Average requests per day below 50% of baseline |

## Data handling

The supplied JSON covers October 1–30, 2026, with 241 input rows and 240 clean rows spanning eight services and four regions. The alerts highlight search. The issue log records these eight cleaning decisions.

| Issue | Where | Action and rationale |
|---|---|---|
| Exact duplicate | payments-api, Oct 12 | Kept one row to prevent double counting |
| Mislabelled service | Payments-API, Oct 19 | Relabelled as web-gateway. It was the only missing service in that region and 588,035 requests fit its traffic profile |
| Missing p95 | media-resize, Oct 5 and auth-api, Oct 15 | Kept both rows and omitted missing values from latency calculations |
| Negative cost | search, Oct 9, −$130.28 | Omitted the cost from totals because the intended amount is unknown |
| Integer cost | notifications, Oct 17 and 21, and reports, Oct 30 | Stored cost as decimal, retaining its value |

Other date/service/region conflicts keep the first row and are logged. Invalid counts are excluded from traffic and error-rate calculations. Missing observations stay gaps. The supplied series has a regular weekend traffic dip, so the dashboard uses rates and daily averages to compare performance.

## Architecture and API

Domain defines the records. Application cleans rows and calculates metrics. Infrastructure stores them in SQLite using EF Core. The ASP.NET Core API validates filters, applies per-IP rate limiting, logs requests as JSON, and serves the built React SPA.

The seed defaults to `data/service-usage.json` beside the API binaries. Set `Data__SeedPath` to supply a different JSON file, and point `ConnectionStrings__Default` at a fresh SQLite file to import it. The seed runs when the usage table is empty.

| GET under /api/v1 | Returns |
|---|---|
| /health | API status |
| /services, /regions | Filter choices |
| /date-range | Dataset date bounds |
| /summary | Current and baseline KPIs with relative deltas |
| /alerts | Reliability and traffic alerts |
| /trend | Daily error rate, p95, requests, or cost |
| /service-health | Service status, metrics, and sparklines |
| /data-issues | Cleaning audit entries |
| /usage | Clean daily observations |

Data routes accept `service`, `region`, `from`, `to`, and `q`. Dates use `YYYY-MM-DD`. The trend route also accepts `metric=errorRate|p95|requests|cost`.

## Scope and use of Codex

The first version is read-only. SQLite is built from the seed locally and in the container, which keeps setup small. A mean of daily p95 measurements is the available latency comparison. Computing a true percentile over the whole period would require request-level measurements or mergeable latency histograms.

Codex implemented the application from the guide and used the supplied JSON to verify the cleaning rules. The frontend layout follows the written specification. Cloud Run deployment is outside this local build.
