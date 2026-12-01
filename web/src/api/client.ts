export async function fetchApi<T>(path: string, query: string, signal: AbortSignal): Promise<T> {
  const response = await fetch('/api/v1/' + path + (query ? '?' + query : ''), { signal });
  if (!response.ok) {
    const problem = await response.json().catch(() => null);
    throw new Error(problem?.detail ?? 'Unable to load data (' + response.status + ').');
  }
  return response.json();
}
