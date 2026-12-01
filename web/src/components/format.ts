import type { Metric, Status, Summary } from '../types';

export const statusLabel: Record<Status, string> = {
  healthy: 'Healthy', worsening: 'Worsening', possiblyDown: 'May be down', trafficDrop: 'Traffic drop',
};

export const metrics: { key: keyof Summary; metric: Metric; label: string; short: string }[] = [
  { key: 'requestsPerDay', metric: 'requests', label: 'Requests served/day', short: 'Requests' },
  { key: 'errorRatePct', metric: 'errorRate', label: 'Error rate', short: 'Error rate' },
  { key: 'p95Ms', metric: 'p95', label: 'p95 latency', short: 'p95 latency' },
  { key: 'costPerDay', metric: 'cost', label: 'Cost/day', short: 'Cost' },
];

export function formatValue(value: number | null, metric: Metric) {
  if (value === null) return '—';
  if (metric === 'errorRate') return value.toFixed(2) + '%';
  if (metric === 'p95') return Math.round(value).toLocaleString('en-US') + ' ms';
  if (metric === 'cost') return value.toLocaleString('en-US', { style: 'currency', currency: 'USD' });
  return Math.round(value).toLocaleString('en-US');
}

export const displayDate = (date: string) => new Intl.DateTimeFormat('en-US', {
  month: 'short', day: 'numeric', timeZone: 'UTC',
}).format(new Date(date + 'T00:00:00Z'));
