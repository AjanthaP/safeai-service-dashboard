export type Filters = { service: string; region: string; from: string; to: string; q: string };
export type DateRange = { min: string | null; max: string | null };
export type Kpi = { current: number | null; baseline: number | null; deltaPct: number | null };
export type Summary = {
  requestsPerDay: Kpi;
  errorRatePct: Kpi;
  p95Ms: Kpi;
  costPerDay: Kpi;
};
export type Metric = 'errorRate' | 'p95' | 'requests' | 'cost';
export type Point = { date: string; value: number | null };
export type Status = 'healthy' | 'worsening' | 'possiblyDown' | 'trafficDrop';
export type Alert = { service: string; kind: Exclude<Status, 'healthy'>; message: string; metric: string; current: number | null; baseline: number | null };
export type ServiceHealth = { service: string; region: string; status: Status; metrics: Summary; sparkline: Point[] };
export type DataIssue = { date: string; service: string; region: string; issueType: string; action: string; detail: string };
