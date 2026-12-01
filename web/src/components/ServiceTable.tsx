import { ArrowRight } from 'lucide-react';
import { Line, LineChart, ResponsiveContainer } from 'recharts';
import type { Result } from '../hooks/useDashboard';
import type { ServiceHealth } from '../types';
import { formatValue, metrics, statusLabel } from './format';
import { Delta } from './Overview';
import { ResultView } from './ResultView';

export function ServiceTable({ result, select }: { result: Result<ServiceHealth[]>; select: (service: string) => void }) {
  return <section className="panel" aria-labelledby="healthTitle">
    <div className="panelHeader"><div><h2 id="healthTitle">Service health</h2><p>Current period vs. baseline by service</p></div></div>
    <ResultView result={result}>{rows => rows.length ? <div className="tableScroll"><table>
      <thead><tr><th scope="col">Service</th><th scope="col">Status</th>
        {metrics.map(item => <th key={item.key} scope="col">{item.label}</th>)}
        <th scope="col">Recent error rate</th></tr></thead>
      <tbody>{rows.map(row => <tr key={row.service + '/' + row.region} onClick={() => select(row.service)}>
        <th scope="row"><button className="serviceLink" onClick={event => { event.stopPropagation(); select(row.service); }}>
          {row.service}<ArrowRight size={13} aria-hidden="true"/>
        </button><small>{row.region}</small></th>
        <td><span className={'pill ' + row.status}>{statusLabel[row.status]}</span></td>
        {metrics.map(({ key, metric }) => <td key={key}>
          <span>{formatValue(row.metrics[key].current, metric)}</span><br/>
          <Delta kpi={row.metrics[key]} higherIsGood={metric === 'requests'}/>
        </td>)}
        <td><div className="sparkline" role="img" aria-label={'Recent error rate for ' + row.service}>
          <ResponsiveContainer width="100%" height="100%"><LineChart data={row.sparkline}>
            <Line dataKey="value" dot={false} stroke={row.status === 'healthy' ? '#5546d8' : '#bf344b'} strokeWidth={2} isAnimationActive={false} connectNulls={false}/>
          </LineChart></ResponsiveContainer>
        </div></td>
      </tr>)}</tbody>
    </table></div> : <p className="feedback">No services match these filters.</p>}</ResultView>
  </section>;
}
