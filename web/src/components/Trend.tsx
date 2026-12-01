import { CartesianGrid, Line, LineChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts';
import { displayDate, formatValue, metrics } from './format';
import { ResultView } from './ResultView';
import type { Metric, Point } from '../types';
import type { Result } from '../hooks/useDashboard';

export function Trend({ result, metric, setMetric }: { result: Result<Point[]>; metric: Metric; setMetric: (metric: Metric) => void }) {
  return <section className="panel chartPanel" aria-labelledby="trendTitle">
    <div className="panelHeader">
      <div><h2 id="trendTitle">Daily trends</h2><p>{metrics.find(item => item.metric === metric)?.label} by day</p></div>
      <div className="segments" aria-label="Trend metric">
        {metrics.map(item => <button key={item.metric} aria-pressed={item.metric === metric} onClick={() => setMetric(item.metric)}>{item.short}</button>)}
      </div>
    </div>
    <ResultView result={result}>{points => points.some(point => point.value !== null) ? <div className="chart">
      <ResponsiveContainer width="100%" height="100%">
        <LineChart data={points} margin={{ top: 12, right: 18, bottom: 5, left: 6 }} accessibilityLayer>
          <CartesianGrid vertical={false} stroke="#e6e9f1" strokeDasharray="4 4"/>
          <XAxis dataKey="date" tickFormatter={displayDate} tickLine={false} axisLine={false} minTickGap={25} tick={{ fontSize: 12, fill: '#596580' }}/>
          <YAxis tickFormatter={value => metric === 'requests' || metric === 'cost' ? Intl.NumberFormat('en-US', { notation: 'compact' }).format(value) : formatValue(value, metric)}
            width={75} tickLine={false} axisLine={false} tick={{ fontSize: 12, fill: '#596580' }}/>
          <Tooltip labelFormatter={displayDate} formatter={(value: number) => [formatValue(value, metric), metrics.find(item => item.metric === metric)?.short]}/>
          <Line type="linear" dataKey="value" stroke="#5546d8" strokeWidth={2.6} dot={points.filter(point => point.value !== null).length === 1} activeDot={{ r: 5 }} connectNulls={false} isAnimationActive={false}/>
        </LineChart>
      </ResponsiveContainer>
    </div> : <p className="feedback">No observations for these filters.</p>}</ResultView>
  </section>;
}
