import { Search, SlidersHorizontal } from 'lucide-react';
import { useRegions, useServices } from '../hooks/useDashboard';
import type { DateRange, Filters } from '../types';

export function FilterBar({ filters, range, update, reset }: {
  filters: Filters; range?: DateRange; update: (key: keyof Filters, value: string) => void; reset: () => void;
}) {
  const services = useServices(filters.region);
  const regions = useRegions(filters.service);
  const options = (values: string[] | undefined, selected: string) =>
    [...new Set([...(values ?? []), ...(selected ? [selected] : [])])];
  return <div className="filters" aria-label="Dashboard filters">
    <SlidersHorizontal size={17} className="filterIcon" aria-hidden="true"/>
    <label><span id="serviceFilterLabel">Service</span><select aria-labelledby="serviceFilterLabel" value={filters.service} onChange={event => update('service', event.target.value)}>
      <option value="">All services</option>
      {options(services.data, filters.service).map(value => <option key={value}>{value}</option>)}
    </select></label>
    <label><span id="regionFilterLabel">Region</span><select aria-labelledby="regionFilterLabel" value={filters.region} onChange={event => update('region', event.target.value)}>
      <option value="">All regions</option>
      {options(regions.data, filters.region).map(value => <option key={value}>{value}</option>)}
    </select></label>
    <label>From<input type="date" value={filters.from || range?.min || ''} max={filters.to || range?.max || undefined}
      onChange={event => update('from', event.target.value)}/></label>
    <label>To<input type="date" value={filters.to || range?.max || ''} min={filters.from || range?.min || undefined}
      onChange={event => update('to', event.target.value)}/></label>
    <label className="search">Search service health<span><Search size={16} aria-hidden="true"/>
      <input type="search" placeholder="Service or region" value={filters.q} onChange={event => update('q', event.target.value)}/>
    </span></label>
    <button className="reset" type="button" onClick={reset}>Reset</button>
    {(services.error || regions.error) && <p role="alert" className="filterError">{services.error ?? regions.error}</p>}
  </div>;
}
