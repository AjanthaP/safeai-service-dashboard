import { Activity, AlertTriangle, ArrowDownRight, ArrowUpRight, CheckCircle2, CircleDollarSign, Gauge, Layers3 } from 'lucide-react';
import { formatValue, metrics, statusLabel } from './format';
import { ResultView } from './ResultView';
import type { Result } from '../hooks/useDashboard';
import type { Alert, Kpi, Summary } from '../types';

const icons = [Layers3, Activity, Gauge, CircleDollarSign];

export function Delta({ kpi, higherIsGood = false }: { kpi: Kpi; higherIsGood?: boolean }) {
  const value = kpi.deltaPct;
  if (value === null) return <span className="delta">—</span>;
  const Icon = value >= 0 ? ArrowUpRight : ArrowDownRight;
  const tone = value === 0 ? '' : (value > 0) === higherIsGood ? ' good' : ' bad';
  return <span className={'delta' + tone}><Icon size={13} aria-hidden="true"/>{value > 0 ? '+' : ''}{value.toFixed(1)}%</span>;
}

export function Alerts({ result, select }: { result: Result<Alert[]>; select: (service: string) => void }) {
  return <section aria-labelledby="alertsTitle">
    <div className="sectionTitle"><h2 id="alertsTitle">Needs attention</h2></div>
    <ResultView result={result}>{alerts => alerts.length ? <div className="alerts">
      {alerts.map(alert => <button className="alert" key={alert.service + alert.kind} onClick={() => select(alert.service)}>
        <span className="alertIcon"><AlertTriangle size={19} aria-hidden="true"/></span>
        <span><strong>{alert.service}</strong> <span className="alertKind">{statusLabel[alert.kind]}</span><br/>{alert.message}</span>
        <ArrowUpRight className="alertArrow" size={18} aria-hidden="true"/>
      </button>)}
    </div> : <p className="allClear"><CheckCircle2 size={18}/> Nothing needs attention</p>}</ResultView>
  </section>;
}

export function Overview({ result }: { result: Result<Summary> }) {
  return <section aria-labelledby="overviewTitle">
    <div className="sectionTitle"><h2 id="overviewTitle">Performance overview</h2><span>Latest 7 days vs. prior days</span></div>
    <ResultView result={result}>{summary => <div className="kpis">{metrics.map(({ key, metric, label }, index) => {
      const Icon = icons[index];
      return <article className="kpi" key={key}>
        <div className="kpiLabel"><span className="kpiIcon"><Icon size={17} aria-hidden="true"/></span>{label}</div>
        <strong className="kpiValue">{formatValue(summary[key].current, metric)}</strong>
        <div className="kpiFoot"><Delta kpi={summary[key]} higherIsGood={metric === 'requests'}/><span>vs. baseline</span></div>
      </article>;
    })}</div>}</ResultView>
  </section>;
}
