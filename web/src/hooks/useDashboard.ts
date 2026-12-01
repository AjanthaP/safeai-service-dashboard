import { useEffect, useState } from 'react';
import { fetchApi } from '../api/client';
import type { Alert, DataIssue, DateRange, Metric, Point, ServiceHealth, Summary } from '../types';

export type Result<T> = { loading: boolean; data?: T; error?: string };

function useEndpoint<T>(path: string, query = ''): Result<T> {
  const key = path + '?' + query;
  const [result, setResult] = useState<Result<T> & { key: string }>({ key, loading: true });
  useEffect(() => {
    const controller = new AbortController();
    fetchApi<T>(path, query, controller.signal)
      .then(data => { if (!controller.signal.aborted) setResult({ key, data, loading: false }); })
      .catch(error => {
        if (!controller.signal.aborted) setResult({ key, error: error.message, loading: false });
      });
    return () => controller.abort();
  }, [path, query, key]);
  return result.key === key ? result : { loading: true };
}

export const useServices = (region: string) => useEndpoint<string[]>('services', region ? new URLSearchParams({ region }).toString() : '');
export const useRegions = (service: string) => useEndpoint<string[]>('regions', service ? new URLSearchParams({ service }).toString() : '');
export const useDateRange = () => useEndpoint<DateRange>('date-range');
export const useSummary = (query: string) => useEndpoint<Summary>('summary', query);
export const useAlerts = (query: string) => useEndpoint<Alert[]>('alerts', query);
export const useTrend = (query: string, metric: Metric) => {
  const params = new URLSearchParams(query);
  params.set('metric', metric);
  return useEndpoint<Point[]>('trend', params.toString());
};
export const useServiceHealth = (query: string) => useEndpoint<ServiceHealth[]>('service-health', query);
export const useDataIssues = (query: string) => useEndpoint<DataIssue[]>('data-issues', query);
