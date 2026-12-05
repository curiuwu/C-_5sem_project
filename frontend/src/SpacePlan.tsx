import { useId } from 'react';
import type { Resource } from './types';

export type PlaceStatus = 'Available' | 'Occupied' | 'Unavailable' | 'Unknown';
type Props = {
  resources: Resource[];
  kind: 'loft' | 'focus' | 'meeting';
  status: (resource: Resource) => PlaceStatus;
  selected?: number;
  onSelect?: (id: number) => void;
};

const statusLabel: Record<PlaceStatus, string> = {
  Available: 'Свободно', Occupied: 'Занято', Unavailable: 'Недоступно', Unknown: 'Уточняется',
};

export function SpacePlan({ resources, kind, status, selected, onSelect }: Props) {
  const hatch = useId();
  const columns = kind === 'meeting' ? 2 : kind === 'focus' ? 4 : 3;
  const rowHeight = kind === 'meeting' ? 280 : 165;
  const height = Math.max(400, 400 + (Math.ceil(resources.length / columns) - (kind === 'meeting' ? 1 : 2)) * rowHeight);
  const width = kind === 'meeting' ? 340 : kind === 'focus' ? 130 : 150;
  return (
    <svg className="plan v5-plan" viewBox={`0 0 800 ${height}`} role={onSelect ? 'group' : 'img'} aria-label={onSelect ? 'Схема помещения' : 'Место на схеме'}>
      <defs>
        <pattern id={hatch} width="10" height="10" patternUnits="userSpaceOnUse" patternTransform="rotate(45)">
          <rect width="10" height="10" fill="#2E2E36" />
          <path d="M0 0v10" stroke="#55555F" strokeWidth="4" />
        </pattern>
      </defs>
      <rect className="walls" x="12" y="12" width="776" height={height - 24} rx="22" />
      <text className="entry" x="30" y={height - 24}>Вход</text>
      {resources.map((resource, index) => {
        const x = kind === 'meeting' ? 40 + index % columns * 380 : kind === 'focus' ? 60 + index % columns * 180 : 70 + index % columns * 250;
        const y = (kind === 'focus' ? 110 : 70) + Math.floor(index / columns) * rowHeight;
        const state = status(resource);
        const active = resource.id === selected;
        const blocked = state === 'Occupied' || state === 'Unavailable';
        const interactive = Boolean(onSelect);
        return (
          <g key={resource.id} transform={`translate(${x} ${y})`}
            className={`pl ${active ? 'on' : ''} ${blocked ? 'v5-place-unavailable' : ''}`}
            role={interactive ? 'button' : undefined} tabIndex={interactive && !blocked ? 0 : undefined}
            aria-label={interactive ? `${resource.name}: ${statusLabel[state]}` : undefined}
            aria-pressed={interactive ? active : undefined} aria-disabled={interactive ? blocked : undefined}
            onClick={interactive && !blocked ? () => onSelect?.(resource.id) : undefined}
            onKeyDown={interactive && !blocked ? event => {
              if (event.key !== 'Enter' && event.key !== ' ') return;
              event.preventDefault();
              onSelect?.(resource.id);
            } : undefined}>
            <rect className="shape" width={width} height={kind === 'meeting' ? 240 : 76} rx={kind === 'meeting' ? 18 : 12}
              style={blocked ? { fill: `url(#${hatch})` } : undefined} />
            {kind === 'meeting' && <>
              <ellipse className="table" cx="170" cy="120" rx="96" ry="44" />
              {[100, 170, 240].flatMap(cx => [60, 180].map(cy =>
                <circle key={`${cx}-${cy}`} className="chair" cx={cx} cy={cy} r="10" />))}
            </>}
            {kind === 'loft' && [43, 107].flatMap(cx => [-14, 90].map(cy =>
              <circle key={`${cx}-${cy}`} className="chair" cx={cx} cy={cy} r="12" />))}
            {kind === 'focus' && <rect className="chair" x="21" y="-12" width="88" height="10" rx="5" />}
            <text className="nm" x={width / 2} y={kind === 'meeting' ? 26 : 32}>{resource.name}</text>
            <text className="sub" x={width / 2} y={kind === 'meeting' ? 46 : 54}>
              {active ? 'Выбрано' : state === 'Unknown' ? '' : statusLabel[state]}
            </text>
          </g>
        );
      })}
    </svg>
  );
}
