import { Activity, CalendarDays } from 'lucide-react';
import { useEffect, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { DataNotes } from './components/DataNotes';
import { FilterBar } from './components/Filters';
import { Alerts, Overview } from './components/Overview';
import { ServiceTable } from './components/ServiceTable';
import { Trend } from './components/Trend';
import { displayDate } from './components/format';
import { useAlerts, useDataIssues, useDateRange, useServiceHealth, useSummary, useTrend } from './hooks/useDashboard';
import type { Filters, Metric } from './types';
import './styles.css';

const empty: Filters = { service: '', region: '', from: '', to: '', q: '' };

function readFilters(): Filters {
  const params = new URLSearchParams(location.search);
  return { service: params.get('service') ?? '', region: params.get('region') ?? '',
    from: params.get('from') ?? '', to: params.get('to') ?? '', q: params.get('q') ?? '' };
}

function queryOf(filters: Filters) {
  return new URLSearchParams(Object.entries(filters).filter(([, value]) => value !== '')).toString();
}

function App() {
  const [filters, setFilters] = useState(readFilters);
  const [search, setSearch] = useState(filters.q);
  const [metric, setMetric] = useState<Metric>('errorRate');
  const range = useDateRange();
  useEffect(() => {
    const timer = window.setTimeout(() => setSearch(filters.q.trim()), 300);
    return () => window.clearTimeout(timer);
  }, [filters.q]);
  useEffect(() => {
    const restore = () => setFilters(readFilters());
    window.addEventListener('popstate', restore);
    return () => window.removeEventListener('popstate', restore);
  }, []);

  function change(next: Filters) {
    setFilters(next);
    const query = queryOf(next);
    history.replaceState(null, '', location.pathname + (query ? '?' + query : '') + location.hash);
  }

  const select = (service: string) => change({ ...filters, service });
  const query = queryOf({ ...filters, q: '' });
  const tableQuery = queryOf({ ...filters, q: search });
  const alerts = useAlerts(query);
  const overview = useSummary(query);
  const trend = useTrend(query, metric);
  const health = useServiceHealth(tableQuery);
  const notes = useDataIssues(query);
  const start = filters.from || range.data?.min;
  const end = filters.to || range.data?.max;

  return <>
    <header className="topbar"><div className="shell topbarInner">
      <div className="brand"><span className="brandMark"><Activity size={20} aria-hidden="true"/></span>SafeAI</div>
      <span className="topbarDivider"/><span className="workspace">Operations</span>
    </div></header>
    <main className="shell content">
      <div className="pageHeader"><div><h1>Service Operations</h1><p>Monitor reliability, traffic, and cost across your services.</p></div>
        {start && end && /^\d{4}-\d{2}-\d{2}$/.test(start) && /^\d{4}-\d{2}-\d{2}$/.test(end) &&
          Number.isFinite(Date.parse(start)) && Number.isFinite(Date.parse(end)) &&
          <span className="dateChip"><CalendarDays size={16}/> {displayDate(start)} – {displayDate(end)}, {end.slice(0, 4)}</span>}
      </div>
      {range.error && <p className="feedback" role="alert">{range.error}</p>}
      <FilterBar filters={filters} range={range.data} update={(key, value) => change({ ...filters, [key]: value })} reset={() => change(empty)}/>
      <Alerts result={alerts} select={select}/>
      <Overview result={overview}/>
      <Trend result={trend} metric={metric} setMetric={setMetric}/>
      <ServiceTable result={health} select={select}/>
      <DataNotes result={notes}/>
    </main>
  </>;
}

createRoot(document.getElementById('root')!).render(<App/>);
