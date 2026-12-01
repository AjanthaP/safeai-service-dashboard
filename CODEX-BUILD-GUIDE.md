# Building the Ops Dashboard with Codex: a step-by-step guide

This guide walks you through building the take-home ops dashboard with OpenAI Codex, one prompt at a time. Each step has a prompt you paste into Codex, what Codex should produce, and checks you run before moving on. Commit after every step that passes, so you can roll back if Codex goes sideways.

Total time budget is about an hour for the core. Steps marked **(stretch)** are optional.

---

## 0. Before you start

**You need:** .NET 8 SDK, Node 20+, Docker, Git, Codex (CLI or IDE extension), and the data file `service-usage.json`.

**Create the repo:**

```bash
mkdir ops-dashboard && cd ops-dashboard
git init
mkdir data && cp /path/to/service-usage.json data/
```

**Add an `AGENTS.md`** at the repo root before your first prompt. Codex reads this file automatically on every task, so it keeps the rules in front of it and you don't repeat them in every prompt. Paste this in:

```markdown
# AGENTS.md

## Project
Ops dashboard for an operations lead who has 10 minutes each morning.
30 days of usage data (2026-10-01 .. 2026-10-30) for 8 services, one region per service,
in data/service-usage.json: a flat array of
{date, service, region, requests, errors, p95_ms, cost_usd}.

## Stack (do not change without asking)
- Backend: .NET 8 Minimal API, clean architecture:
  src/OpsDashboard.Domain, src/OpsDashboard.Application,
  src/OpsDashboard.Infrastructure, src/OpsDashboard.Api
- SQLite via EF Core, database built and seeded from the JSON at startup
- Serilog (JSON console logs), built-in ASP.NET Core rate limiter
- Tests: xUnit in tests/OpsDashboard.Tests
- Frontend: React + Vite + TypeScript + Recharts in web/, built into the API's wwwroot
- One Dockerfile (multi-stage), deployable to Google Cloud Run (listens on $PORT)

## Rules
- SOLID: depend on interfaces, inject through DI, one responsibility per class.
- Domain has no dependencies. Application depends only on Domain.
  Infrastructure implements Application interfaces. Api only wires and maps HTTP.
- No secrets in the repo. No hard-coded absolute paths.
- All data cleaning happens in the backend, never in the browser.
- Every data-cleaning rule gets a unit test.
- Keep changes small. After each task, list the files you changed and how to verify.
```

Commit: `git add . && git commit -m "Add data and agent instructions"`

---

## 1. Ask for a plan, then push back

The brief explicitly asks you to do this. Don't skip it; it's also where you catch bad assumptions before any code exists.

**Prompt:**

```text
Read AGENTS.md and data/service-usage.json. Do not write code yet.

1. Profile the data: row count, date range, services, regions, and every data
   quality problem you can find (duplicates, conflicting rows, bad names, nulls,
   negative or odd values, missing days, weekly patterns). Show the evidence for each.
2. Propose a plan: solution layout, database tables, API endpoints, the 2-3 numbers
   an ops lead should see first, and how the page points out a worsening service.
3. For each data problem, propose how to handle it and why.
```

**Then push back.** Compare its answer with the decisions below. Where Codex differs, tell it which one you want and why. Typical pushback:

```text
Changes to your plan:
- Never sum conflicting rows for the same date+service+region. Keep the first and log the conflict.
- Do not flip a negative cost to positive. We can't know the right value, so exclude it from cost and flag it.
- Weekends drop traffic ~40%. That's real, not missing data. Compare rates (error %, p95), not raw counts.
- Missing days are gaps, not zeros. Don't fill them.
- "Last 7 days" means relative to the latest date in the data, not today's date.
Update the plan with these and confirm before coding.
```

**What Codex should find** (if it misses one, point it out):

| Issue | Where | How we handle it |
|---|---|---|
| Exact duplicate row | payments-api, 2026-10-12 | Drop the copy, log it |
| Same key, different values | any date+service+region | Keep first, never sum, log it |
| Mislabelled service `Payments-API` | 2026-10-19 (588k req, p95 46ms, $147) | It's web-gateway's row: web-gateway has no Oct 19 row and the numbers match its profile. Relabel to web-gateway, log it |
| Null `p95_ms` | media-resize 10-05, auth-api 10-15 | Exclude from latency stats only, keep requests/errors |
| Negative cost | search 10-09 (-130.28) | Exclude from cost totals, flag it, don't flip the sign |
| Integer costs | 3 rows | Cast to decimal, cosmetic only |
| Weekend dips | every Sat/Sun | Real behaviour; use rates for trends |
| Missing days | various | Gaps in the chart, not zeros |

**Agreed decisions to lock in:**

- **Numbers on the page:** requests served/day, error rate, p95 latency, cost/day. Each compares the last 7 days of the selected range with the days before.
- **Worsening rule:** last 7 days vs the prior 23 days, per service. Flag if error rate is more than 2x baseline **and** above 1%, **or** p95 is more than 1.5x baseline.
- **Traffic alert:** any zero or missing day in the last 7 days means "may be down"; average requests/day below 50% of baseline means "traffic drop".
- **Expected headline:** search degrades from about Oct 21. Error rate goes from ~0.6% to ~3.6% and p95 from ~240ms to ~1.4s. If your page doesn't flag search, something is wrong.

**Check:** the plan lists the 4 projects, the 4 tables, the endpoints below, and the handling table above. Save it: ask Codex to write it to `docs/PLAN.md`, then commit.

---

## 2. Scaffold the solution

**Prompt:**

```text
Scaffold the solution exactly as in AGENTS.md and docs/PLAN.md:
- OpsDashboard.sln with src/OpsDashboard.Domain, .Application, .Infrastructure, .Api
  and tests/OpsDashboard.Tests (xUnit). Set project references so Domain has none,
  Application -> Domain, Infrastructure -> Application, Api -> Application + Infrastructure,
  Tests -> Application + Infrastructure.
- Api: Minimal API with GET /api/v1/health returning {"status":"ok"}.
- web/: Vite React TypeScript app with Recharts installed. Configure the Vite dev
  server to proxy /api to http://localhost:5000, and set the build output to
  ../src/OpsDashboard.Api/wwwroot.
- Add .gitignore for .NET, Node, and *.db files.
Don't add business logic yet.
```

**Checks:**

```bash
dotnet build                         # succeeds, no warnings about references
dotnet run --project src/OpsDashboard.Api --urls http://localhost:5000
curl localhost:5000/api/v1/health    # {"status":"ok"}
cd web && npm install && npm run build && ls ../src/OpsDashboard.Api/wwwroot
```

Commit.

---

## 3. Domain and data-cleaning rules (the most important step)

This is the part reviewers look at hardest. Keep it pure: no database, no HTTP.

**Prompt:**

```text
In OpsDashboard.Domain, add:
- Entities: Service, Region, UsageRecord (service, region, date, requests, errors,
  p95Ms nullable, costUsd nullable), DataIssue (date, service, region, issueType,
  action, detail).
- IssueType enum: ExactDuplicate, ConflictingRow, MislabelledService, NullP95,
  NegativeCost, IntegerCost, InvalidCounts.

In OpsDashboard.Application, add an IUsageCleaner interface and a UsageCleaner
implementation. Input: raw rows as parsed from JSON. Output: clean records plus a
list of DataIssue. Rules, in this order:
1. Normalise service names: trim and lowercase.
2. Exact duplicates (all fields equal): keep one, log ExactDuplicate.
3. If a normalised name now collides with an existing row for the same date+region,
   check whether exactly one other service in that region has no row that day and
   the row's requests are within 0.5x-2x of that service's median. If so, relabel
   to that service and log MislabelledService. Otherwise drop and log.
4. Same date+service+region with different values: keep the first, never sum,
   log ConflictingRow.
5. p95_ms null: keep the row, log NullP95. Latency stats must skip it.
6. cost_usd < 0: set cost to null (excluded from cost), log NegativeCost. Don't flip it.
7. errors > requests or negative counts: exclude from rates, log InvalidCounts.
8. Integer cost: cast to decimal, log IntegerCost (info only).
Missing days stay missing. Do not insert zero rows.

Then add unit tests in OpsDashboard.Tests, one per rule, using small in-memory
inputs, plus one test that runs the cleaner on data/service-usage.json and asserts:
- payments-api has exactly one row on 2026-10-12
- web-gateway has a row on 2026-10-19 with ~588k requests, and no second
  payments-api row exists that day
- search on 2026-10-09 has null cost and a NegativeCost issue
- media-resize 2026-10-05 and auth-api 2026-10-15 have null p95 and are kept
```

**Checks:**

```bash
dotnet test     # all green
```

Read the tests yourself. If a test just asserts what the code does instead of what the rule says, push back: *"This test would pass even if we summed conflicts. Rewrite it so it fails if rows are summed."*

Commit.

---

## 4. Infrastructure: SQLite, seeding, logging, rate limiting

**Prompt:**

```text
In OpsDashboard.Infrastructure:
- EF Core with SQLite. Tables:
  regions(id, code unique),
  services(id, name unique),
  usage(id, service_id, region_id, period_type default 'daily', period_start date,
        requests, errors, p95_ms null, cost_usd null),
        with a UNIQUE index on (service_id, region_id, period_type, period_start),
  data_issues_log(id, date, service, region, issue_type, action, detail).
- A DatabaseSeeder hosted service: on startup, ensure the DB is created, and if
  usage is empty, read the JSON (path from configuration "Data:SeedPath", default
  data/service-usage.json), run IUsageCleaner, and insert records and issues in
  one transaction. Log counts with Serilog.
- An IUsageRepository interface in Application, implemented here, that returns
  filtered records by service, region, from, to.

In OpsDashboard.Api:
- Serilog: JSON to console, request logging middleware, enrich with request id.
- Built-in rate limiter (AddRateLimiter), fixed window, 100 requests/min per IP on
  /api routes, returning 429 with a JSON problem body.
- Register everything through DI extension methods (AddApplication, AddInfrastructure).
- The DB file path comes from configuration "ConnectionStrings:Default",
  default "Data Source=opsdashboard.db".
```

**Checks:**

```bash
rm -f src/OpsDashboard.Api/opsdashboard.db
dotnet run --project src/OpsDashboard.Api --urls http://localhost:5000
# Logs are JSON and show something like "Seeded 240 usage rows, N data issues"
sqlite3 src/OpsDashboard.Api/opsdashboard.db "select count(*) from usage; select issue_type, count(*) from data_issues_log group by 1;"
for i in $(seq 1 110); do curl -s -o /dev/null -w "%{http_code}\n" localhost:5000/api/v1/health; done | sort | uniq -c   # some 429s
```

Restart the app and confirm it doesn't seed twice. Commit.

---

## 5. Application services and API endpoints

All data endpoints accept the same optional filters: `service`, `region`, `from`, `to` (YYYY-MM-DD), and `q` (search text matched against service and region names).

| Endpoint | Returns |
|---|---|
| `GET /api/v1/health` | `{status}` |
| `GET /api/v1/services?region=` | service names, optionally only in a region |
| `GET /api/v1/regions?service=` | region codes, optionally only for a service |
| `GET /api/v1/date-range` | `{min, max}` dates in the data |
| `GET /api/v1/summary` | 4 KPIs, each `{current, baseline, deltaPct}`: requestsPerDay, errorRatePct, p95Ms, costPerDay |
| `GET /api/v1/alerts` | list of `{service, kind (worsening, possiblyDown, trafficDrop), message, metric, current, baseline}` |
| `GET /api/v1/trend?metric=` | daily series per date; metric is `errorRate`, `p95`, `requests` or `cost`; gaps stay null |
| `GET /api/v1/service-health` | one row per service: status, error rate, p95, requests/day, cost/day, deltas, 14-day sparkline |
| `GET /api/v1/data-issues` | rows from data_issues_log |
| `GET /api/v1/usage` | clean daily rows (for debugging and export) |

**Prompt:**

```text
Implement the endpoints in the table in docs/PLAN.md (paste the table if it isn't there).
- Put the logic in Application services behind interfaces: IDashboardService
  (summary, trend, service health), IAlertService (worsening and traffic rules),
  ILookupService (services, regions, date range), IDataIssueService.
- Use a shared UsageFilter record (service, region, from, to, q) bound from the
  query string, validated (bad dates -> 400 problem details).
- "Last 7 days" is the 7 days ending at the latest date in the filtered range;
  baseline is the days before that within the range (up to 23).
- Error rate = sum(errors)/sum(requests) over valid rows. p95 = mean of daily p95
  over non-null rows. Cost/day = sum of non-null cost / days with cost.
- Worsening: error rate > 2x baseline AND > 1%, OR p95 > 1.5x baseline.
- possiblyDown: any missing or zero-request day in the last 7. trafficDrop:
  requests/day < 50% of baseline.
- Api endpoints stay thin: bind, call the service, return JSON.
Add tests for the alert rules with small synthetic data, including one that checks
a weekend dip alone does NOT trigger a traffic drop.
```

**Checks:**

```bash
dotnet test
curl -s localhost:5000/api/v1/alerts | jq          # search is flagged as worsening
curl -s "localhost:5000/api/v1/summary?service=search" | jq
curl -s "localhost:5000/api/v1/trend?metric=p95&service=search" | jq '.[-5:]'   # climbing toward ~1400ms
curl -s "localhost:5000/api/v1/summary?from=2026-13-01" -o /dev/null -w "%{http_code}\n"   # 400
curl -s localhost:5000/api/v1/data-issues | jq length   # duplicates, mislabel, nulls, negative cost, int costs
```

If search isn't flagged, or another service is, ask Codex to print the current and baseline numbers per service and debug from there. Commit.

---

## 6. Frontend

If you have the HTML mockup (`mockup/dashboard-mockup.html`), copy it into the repo and point Codex at it. It is a far better spec than words.

**Prompt:**

```text
Build the page in web/ to match mockup/dashboard-mockup.html (layout and copy,
not its inline data logic: all data comes from the API).
Top to bottom:
1. Sticky filter bar: service dropdown, region dropdown (each narrows the other via
   /services?region= and /regions?service=), from/to date inputs defaulting to
   /date-range, and a search box (debounced 300ms) that filters the service table.
   Keep filters in the URL query string so a link reproduces the view.
2. Alerts strip: red cards from /alerts, each naming the service, what changed and
   by how much. If none, show "Nothing needs attention".
3. Four KPI cards from /summary: Requests served/day, Error rate, p95 latency,
   Cost/day, each with the delta vs baseline, coloured by whether the change is bad.
4. Full-width Recharts line chart from /trend with a metric toggle
   (error rate, p95, requests, cost). Null days render as gaps (connectNulls=false).
5. Service health table from /service-health: status pill, metrics, deltas,
   sparkline. Clicking a row sets the service filter.
6. Data notes at the bottom (collapsed by default) from /data-issues, in plain
   English: what we found and what we did.
Structure: src/api (typed client), src/hooks (one per endpoint), src/components
(one per section), src/types. Handle loading and error states for each section.
No UI framework; plain CSS modules are fine.
```

**Checks:**

```bash
cd web && npm run dev     # with the API running on :5000
```

- Open http://localhost:5173. The search alert is at the top.
- Choose `search`: KPIs and chart change; the p95 line climbs after Oct 21.
- Choose `media-resize` with metric p95: Oct 5 is a gap, not a drop to zero.
- Click a table row: the service filter updates and the URL changes.
- Narrow the date range to Oct 1 to Oct 14: the search alert disappears (the degradation is outside the window).
- `npm run build` succeeds with no TypeScript errors.

Commit.

---

## 7. Serve the frontend from the API and make it one command

**Prompt:**

```text
- In the Api, serve the built SPA from wwwroot (UseDefaultFiles, UseStaticFiles)
  and MapFallbackToFile("index.html") for non-/api routes.
- Add a multi-stage Dockerfile: node:20 stage builds web/, sdk:8.0 stage restores,
  tests and publishes the Api with the web build in wwwroot, aspnet:8.0 runtime stage
  copies the publish output and data/service-usage.json. The app listens on
  http://0.0.0.0:${PORT:-8080}. Run as a non-root user.
- Add .dockerignore (bin, obj, node_modules, *.db, .git).
- Add a Makefile (or run.sh) with: `make run` (docker build + run on 8080),
  `make dev` (API + Vite dev server), `make test`.
```

**Checks:**

```bash
docker build -t ops-dashboard .
docker run --rm -p 8080:8080 ops-dashboard
# open http://localhost:8080 and check the page; curl localhost:8080/api/v1/health
```

The one command for reviewers is `docker build -t ops-dashboard . && docker run --rm -p 8080:8080 ops-dashboard` (or `make run`). Commit.

---

## 8. Deploy to Cloud Run (optional)

You run these yourself; don't give Codex your credentials.

```bash
gcloud run deploy ops-dashboard --source . --region <your-region> --allow-unauthenticated
```

Cloud Run sets `$PORT`, and the SQLite DB is rebuilt from the JSON on each cold start, which is fine for read-only data.

---

## 9. README for reviewers

**Prompt:**

```text
Write README.md for reviewers. Sections:
1. What it is (one paragraph) and a screenshot placeholder.
2. Run it: the one command, plus dev mode and tests.
3. What the page tells an ops lead, and why these numbers.
4. Data issues found and how each is handled (table: issue, where, what we did, why).
   Use the actual rows from the data_issues_log.
5. Alert rules with thresholds.
6. Architecture: projects and their responsibilities, endpoints table.
7. Decisions and trade-offs (SQLite seeded at startup, rates over counts,
   keep-first on conflicts, no sign flip on negative cost).
8. What I'd do next / where I stopped.
9. How I used Codex: plan first, what I pushed back on, what I changed by hand.
Keep it skimmable. No secrets or internal hostnames.
```

Fill in section 9 yourself. Reviewers care about how you steered the tool, so be specific: name two or three things Codex proposed that you rejected, and why.

---

## 10. Final checklist before you submit

- [ ] Fresh clone, `make run` (or the docker command) works with nothing else installed but Docker
- [ ] `dotnet test` passes, and there's a test per cleaning rule
- [ ] Page opens with the search alert visible above the fold
- [ ] Service, region, date range and search filters all work
- [ ] Data notes list the duplicate, the mislabelled row, null p95s and the negative cost
- [ ] No secrets, `.env` files, `.db` files or employer code committed (`git ls-files`)
- [ ] README explains run steps, data handling, and where you stopped
- [ ] Repo is public: `git remote add origin <url> && git push -u origin main`

---

## Tips for working with Codex

- **One step per task.** Big prompts produce big, hard-to-review diffs. If a step's diff is more than you can read in five minutes, ask Codex to split it.
- **Ask for evidence.** "Show me the rows that support that" catches made-up data issues.
- **Make it run the checks.** End prompts with "run dotnet test and the curl checks, and show me the output".
- **Push back on silent choices.** If Codex fills missing days with zeros, sums conflicts, or flips negative costs, reject it and point to AGENTS.md.
- **Commit after every green step** so `git diff` always shows just what Codex changed this time.
- **Time-box.** If a step eats more than 15 minutes, stop, commit what works, and write it in the README's "where I stopped".
