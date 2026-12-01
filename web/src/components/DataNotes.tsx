import { ChevronDown, Info } from 'lucide-react';
import type { Result } from '../hooks/useDashboard';
import type { DataIssue } from '../types';
import { displayDate } from './format';
import { ResultView } from './ResultView';

const names: Record<string, string> = {
  ExactDuplicate: 'Duplicate row', ConflictingRow: 'Conflicting row', MislabelledService: 'Mislabelled service',
  NullP95: 'Missing p95 latency', NegativeCost: 'Negative cost', IntegerCost: 'Integer cost', InvalidCounts: 'Invalid counts',
};

export function DataNotes({ result }: { result: Result<DataIssue[]> }) {
  return <details className="panel notes">
    <summary><Info size={18}/> <strong>Data notes</strong>
      {result.data && <span className="noteCount">{result.data.length} recorded</span>}
      <ChevronDown className="chevron" size={18}/></summary>
    <ResultView result={result}>{issues => issues.length ? <ul>{issues.map((issue, index) =>
      <li key={index}><b>{names[issue.issueType] ?? issue.issueType}</b> · {issue.service} · {displayDate(issue.date)}<br/>
        {issue.action}. {issue.detail}</li>)}</ul> : <p className="feedback">No data issues for these filters.</p>}</ResultView>
  </details>;
}
