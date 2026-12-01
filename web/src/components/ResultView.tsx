import type { ReactNode } from 'react';
import type { Result } from '../hooks/useDashboard';

export function ResultView<T>({ result, children }: { result: Result<T>; children: (data: T) => ReactNode }) {
  if (result.error) return <p role="alert" className="feedback">{result.error}</p>;
  if (result.loading || result.data === undefined) return <p role="status" className="feedback">Loading…</p>;
  return <>{children(result.data)}</>;
}
