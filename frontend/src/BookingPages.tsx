import { useEffect, useRef, useState, type ReactNode } from 'react';
import { Link, useLocation, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { api, ApiError } from './api';
import { SpacePlan, type PlaceStatus } from './SpacePlan';
import type { Availability, Resource, Settings, Space, User } from './types';

const zone = 'Europe/Moscow';
const dateKey = (value = new Date()) => value.toLocaleDateString('sv-SE', { timeZone: zone });
const dayLabel = (date: string, options: Intl.DateTimeFormatOptions) =>
  new Intl.DateTimeFormat('ru-RU', { ...options, timeZone: zone }).format(new Date(date + 'T12:00:00+03:00'));
const offsetDay = (date: string, days: number) => dateKey(new Date(new Date(date + 'T12:00:00+03:00').valueOf() + days * 86400000));
const toUtc = (date: string, hour: string) => new Date(`${date}T${hour}:00+03:00`).toISOString();
const hourText = (hour: number) => `${String(hour).padStart(2, '0')}:00`;
const rubles = (kopecks: number) => new Intl.NumberFormat('ru-RU', { style: 'currency', currency: 'RUB', minimumFractionDigits: 0, maximumFractionDigits: 2 }).format(kopecks / 100);
const message = (error: unknown) => error instanceof Error ? error.message : 'Не удалось выполнить запрос.';
const kinds = { loft: 'c-orange', meeting: 'c-violet', focus: 'c-green' } as const;
type Schedule = Partial<Record<number, Availability['resources']>>;
type Draft = { resource?: number; date: string; start?: number; end?: number };

const resourceLabel = (resource: Resource) => resource.tableId !== null && resource.tableId !== undefined
  ? `${resource.tableName ?? `Стол ${resource.tableId}`}, место ${resource.seatNumber ?? resource.name}`
  : resource.name;

function Step({ number, title, note, children }: { number: number; title: string; note?: string; children: ReactNode }) {
  return <section className="pk-step">
    <header><span className="pk-num" aria-hidden="true">{number}</span><h2>{title}</h2>{note && <small>{note}</small>}</header>
    {children}
  </section>;
}

export function BookingPage({ user, confirmation = false }: { user?: User; confirmation?: boolean }) {
  const { id = '' } = useParams();
  const [result, setResult] = useState<{ id: string; space: Space; settings: Settings; resources: Resource[] }>();
  const [failure, setFailure] = useState<{ id: string; message: string }>();
  useEffect(() => {
    let current = true;
    async function load() {
      try {
        const [space, settings] = await Promise.all([api.space(id), api.settings()]);
        const map = space.resources.length ? await api.map(id) : undefined;
        if (current) setResult({ id, space, settings, resources: map?.resources ?? [] });
      } catch (error) {
        if (current) setFailure({ id, message: message(error) });
      }
    }
    void load();
    return () => { current = false; };
  }, [id]);
  if (failure?.id === id) return <p className="v5-notice" role="alert">{failure.message}</p>;
  if (result?.id !== id) return <p role="status">Загружаем пространство…</p>;
  return <BookingFlow key={`${id}/${confirmation}`} {...result} user={user} confirmation={confirmation} />;
}

function BookingFlow({ space, resources, settings, confirmation, user }: {
  space: Space; resources: Resource[]; settings: Settings; confirmation: boolean; user?: User;
}) {
  const [search] = useSearchParams();
  const location = useLocation();
  const navigate = useNavigate();
  const today = dateKey();
  const maxDay = offsetDay(today, settings.advanceDays);
  const opens = Number(settings.opensAt.slice(0, 2));
  const closes = Number(settings.closesAt.slice(0, 2));
  const maxHours = settings.maxDurationMinutes / 60;
  const hours = Array.from({ length: closes - opens }, (_, index) => opens + index);
  const [draft, setDraft] = useState<Draft>(() => {
    const date = search.get('date') ?? '';
    const start = search.get('from'), end = search.get('to');
    return {
      resource: Number(search.get('place')) || undefined,
      date: /^\d{4}-\d{2}-\d{2}$/.test(date) && date >= today && date <= maxDay && Number.isFinite(Date.parse(date + 'T12:00:00+03:00')) ? date : today,
      start: start !== null && hours.includes(Number(start)) ? Number(start) : undefined,
      end: end !== null && hours.includes(Number(end) - 1) ? Number(end) : undefined,
    };
  });
  const [schedule, setSchedule] = useState<{ date: string; values: Schedule }>();
  const [summary, setSummary] = useState<Record<string, number>>({});
  const [scheduleFailure, setScheduleFailure] = useState('');
  const [quote, setQuote] = useState<{ key: string; total: number }>();
  const [warn, setWarn] = useState(() => typeof location.state?.message === 'string' ? location.state.message : '');
  const [reload, setReload] = useState(0);
  const [anchor, setAnchor] = useState<number>();
  const [saving, setSaving] = useState(false);
  const sending = useRef(false);
  const dialog = useRef<HTMLDialogElement>(null);
  const basePath = `/spaces/${space.id}`;
  const kind = space.kind === 'MeetingRoom' ? 'meeting' : space.imageUrl.includes('focus') || space.name.toLocaleLowerCase('ru') === 'фокус' ? 'focus' : 'loft';
  const selected = resources.find(resource => resource.id === draft.resource && resource.isActive);
  const daySchedule = schedule?.date === draft.date ? schedule.values : undefined;
  const start = draft.start, end = draft.end;
  const length = start !== undefined && end !== undefined ? end - start : 0;
  const interval = hours.filter(hour => start !== undefined && end !== undefined && hour >= start && hour < end);

  useEffect(() => {
    const controller = new AbortController();
    setSchedule(undefined);
    setScheduleFailure('');
    if (resources.length === 0) {
      setSchedule({ date: draft.date, values: {} });
      return;
    }
    const load = async () => {
      try {
        const now = Date.now();
        const requested = Array.from({ length: closes - opens }, (_, index) => opens + index)
          .filter(hour => Date.parse(toUtc(draft.date, hourText(hour))) > now);
        const values: Schedule = {};
        // Limit simultaneous queries against the existing interval-based API.
        for (let i = 0; i < requested.length; i += 4) {
          const chunk = requested.slice(i, i + 4);
          const responses = await Promise.all(chunk.map(hour => api.availability(new URLSearchParams({
            spaceId: String(space.id), startUtc: toUtc(draft.date, hourText(hour)), endUtc: toUtc(draft.date, hourText(hour + 1)),
          }), controller.signal)));
          responses.forEach((result, index) => { values[chunk[index]] = result.resources; });
        }
        if (controller.signal.aborted) return;
        setSchedule({ date: draft.date, values });
        const free = new Set(Object.values(values).flat().filter(entry => entry?.status === 'Available').map(entry => entry?.resourceId));
        setSummary(previous => ({ ...previous, [draft.date]: free.size }));
        setDraft(previous => previous.date === draft.date && previous.resource && previous.start === undefined && !free.has(previous.resource)
          ? { ...previous, resource: undefined } : previous);
      } catch (error) {
        if (!controller.signal.aborted) setScheduleFailure(message(error));
      }
    };
    void load();
    return () => controller.abort();
  }, [closes, draft.date, opens, reload, resources.length, space.id]);

  function placeStatus(resource: Resource): PlaceStatus {
    if (!resource.isActive) return 'Unavailable';
    if (!daySchedule) return 'Unknown';
    const candidates = interval.length ? interval : hours.filter(hour => daySchedule[hour]);
    const statuses = candidates.map(hour => daySchedule[hour]?.find(entry => entry.resourceId === resource.id)?.status);
    if (!statuses.length) return 'Unavailable';
    if (statuses.includes('Unavailable') || statuses.includes(undefined)) return 'Unavailable';
    return (interval.length ? statuses.every(status => status === 'Available') : statuses.includes('Available')) ? 'Available' : 'Occupied';
  }

  function hourAvailable(hour: number) {
    return daySchedule?.[hour]?.some(item => item.status === 'Available' && (!selected || item.resourceId === selected.id)) ?? false;
  }

  const allowed = selected !== undefined && length > 0 && length <= maxHours && placeStatus(selected) === 'Available';
  const body = allowed && start !== undefined && end !== undefined ? {
    resourceId: selected.id, startUtc: toUtc(draft.date, hourText(start)), endUtc: toUtc(draft.date, hourText(end)),
  } : undefined;
  const quoteKey = body ? `${body.resourceId}/${body.startUtc}/${body.endUtc}/${reload}` : '';
  const total = quoteKey && quote?.key === quoteKey ? quote.total : undefined;
  useEffect(() => {
    if (!body) return;
    const controller = new AbortController();
    api.quote(body, controller.signal).then(result => {
      if (!controller.signal.aborted) setQuote({ key: quoteKey, total: result.totalKopecks });
    }).catch(error => { if (!controller.signal.aborted) setWarn(message(error)); });
    return () => controller.abort();
  }, [quoteKey]); // The key uniquely identifies the request body and refresh attempt.

  function change(patch: Partial<Draft>) {
    setDraft(previous => ({ ...previous, ...patch }));
    setWarn('');
  }
  function pickDay(date: string) {
    if (!date || date < today || date > maxDay || date === draft.date) return;
    setAnchor(undefined);
    change({ date, start: undefined, end: undefined });
  }
  function pickHour(hour: number) {
    if (anchor === hour) {
      setAnchor(undefined);
      change({ start: undefined, end: undefined });
      return;
    }
    if (anchor === undefined) {
      setAnchor(hour);
      change({ start: hour, end: hour + 1 });
      return;
    }
    const first = Math.min(hour, anchor), last = Math.max(hour, anchor);
    if (last - first + 1 > maxHours || !hours.filter(value => value >= first && value <= last).every(hourAvailable)) {
      setWarn(`Выберите свободный интервал до ${maxHours} ч.`);
      return;
    }
    setAnchor(undefined);
    change({ start: first, end: last + 1 });
  }
  function manual(startHour: number | undefined, endHour: number | undefined) {
    setAnchor(undefined);
    change({ start: startHour, end: endHour });
  }
  function proceed() {
    if (!body || total === undefined) return;
    if (confirmation) {
      dialog.current?.showModal();
      return;
    }
    const params = new URLSearchParams({ place: String(body.resourceId), date: draft.date, from: String(start), to: String(end) });
    navigate(`${basePath}/confirm?${params}`);
  }
  async function book() {
    if (!body || total === undefined || !user || sending.current) return;
    sending.current = true;
    setSaving(true);
    setWarn('');
    try {
      const booking = await api.book(body);
      navigate(`/bookings/${booking.id}`, { replace: true });
    } catch (error) {
      if (error instanceof ApiError && error.status === 409) {
        const params = new URLSearchParams({ date: draft.date });
        navigate(`${basePath}?${params}`, { replace: true, state: { message: 'Это место только что заняли. Выберите другое место или время.' } });
      } else {
        dialog.current?.close();
        setWarn(message(error));
        setReload(value => value + 1);
      }
    } finally {
      sending.current = false;
      setSaving(false);
    }
  }

  const dates = Array.from({ length: Math.min(6, settings.advanceDays) + 1 }, (_, index) => offsetDay(today, index));
  const timeLabel = length > 0 && start !== undefined && end !== undefined ? `${hourText(start)}–${hourText(end)}` : '—';
  const unavailable = length > 0 && daySchedule && selected && !allowed;
  const shortDate = dayLabel(draft.date, { day: 'numeric', month: 'long' });
  return <>
    <Link className="back" to={confirmation ? basePath + location.search : '/spaces'}>← {confirmation ? 'К выбору места и времени' : 'Все пространства'}</Link>
    <div className="phead">
      <div><p className="eyebrow">{confirmation ? 'Бронирование' : 'Пространство'}</p><h1>{confirmation ? 'Подтверждение брони' : space.name}</h1>
        <p className="lead">{confirmation ? space.name : space.description}</p></div>
      <span aria-hidden="true" className={`ico big ${kinds[kind]}`}><svg viewBox="0 0 24 24"><rect x="3" y="5" width="18" height="12" rx="2" /><path d="M8 17v3m8-3v3M7 9h10" /></svg></span>
    </div>
    <div className="pk-tariffs"><div><small>{kind === 'meeting' ? '1 комната · час' : '1 место · час'}</small>
      <b>{resources.some(resource => resource.isActive) ? rubles(selected?.hourlyRateKopecks ?? space.minHourlyRateKopecks) : '—'}</b></div></div>
    <div className="pk">
      <div className="pk-main">
        <Step number={1} title={kind === 'meeting' ? 'Выберите комнату' : 'Выберите место'} note="Одно место на бронь">
          <SpacePlan resources={resources} kind={kind} status={placeStatus} selected={selected?.id} onSelect={id => change({ resource: selected?.id === id ? undefined : id })} />
          <details className="pk-fallback v5-place-list"><summary>Выбрать из списка</summary><div className="chips">
            {resources.map(resource => {
              const status = placeStatus(resource);
              return <button type="button" key={resource.id} className={`btn sm ${resource.id === selected?.id ? '' : 'ghost'}`}
                disabled={status === 'Occupied' || status === 'Unavailable'} aria-pressed={selected?.id === resource.id}
                onClick={() => change({ resource: selected?.id === resource.id ? undefined : resource.id })}>{resourceLabel(resource)}</button>;
            })}
          </div></details>
          {!resources.length && <p className="pk-hint">Для этого пространства пока нет доступных мест.</p>}
        </Step>
        <Step number={2} title="Выберите день" note="Ближайшие 7 дней">
          <div className="pk-days">{dates.map(date => {
            const count = summary[date];
            return <button type="button" className={`pk-day ${date === draft.date ? 'on' : ''}`} key={date}
              aria-label={dayLabel(date, { weekday: 'long', day: 'numeric', month: 'long' })} aria-pressed={date === draft.date} onClick={() => pickDay(date)}>
              <small>{dayLabel(date, { weekday: 'short' })}</small><b>{Number(date.slice(-2))}</b>
              <span>{dayLabel(date, { month: 'short' })}</span>
              {count !== undefined && <em>{count ? `Свободно: ${count}` : 'Нет мест'}</em>}
            </button>;
          })}</div>
        </Step>
        <Step number={3} title="Выберите время" note="Первый клик — начало, второй — последний час">
          <div className="pk-cells">{hours.map(hour => {
            const free = hourAvailable(hour);
            const inRange = interval.includes(hour);
            const edge = inRange && (hour === start || hour === (end ?? 0) - 1);
            return <button type="button" className={`pk-cell ${daySchedule && !free ? 'busy' : ''} ${inRange && free ? edge ? 'edge' : 'in' : ''}`}
              disabled={!free} aria-pressed={inRange} key={hour} onClick={() => pickHour(hour)}>
              <b>{hourText(hour)}</b><small>{daySchedule ? free ? 'свободно' : 'недоступно' : '—'}</small>
            </button>;
          })}</div>
          {!daySchedule && !scheduleFailure && <p className="pk-hint" role="status">Проверяем доступность…</p>}
          {scheduleFailure && <div className="v5-notice" role="alert">{scheduleFailure} <button className="btn sm ghost" onClick={() => setReload(value => value + 1)}>Повторить</button></div>}
        </Step>
        <details className="pk-fallback"><summary>Ввести дату и время вручную</summary>
          <label>Дата<input type="date" value={draft.date} min={today} max={maxDay} onChange={event => pickDay(event.target.value)} /></label>
          <label>Начало<select value={start ?? ''} onChange={event => {
            const value = event.target.value ? Number(event.target.value) : undefined;
            manual(value, value === undefined ? undefined : value + 1);
          }}><option value="">Выберите время</option>{hours.map(hour => <option key={hour} value={hour} disabled={!hourAvailable(hour)}>{hourText(hour)}</option>)}</select></label>
          <label>Окончание<select value={end ?? ''} disabled={start === undefined} onChange={event => manual(start, event.target.value ? Number(event.target.value) : undefined)}>
            <option value="">Выберите время</option>{hours.map(hour => hour + 1).filter(hour => start !== undefined && hour > start && hour - start <= maxHours)
              .map(hour => <option key={hour} value={hour}>{hourText(hour)}</option>)}</select></label>
        </details>
        {confirmation && <>
          <Step number={4} title="Контакты" note="Из профиля">
            <div className="pk-form"><label>Имя<input readOnly value={user?.displayName ?? ''} /></label>
              <label>E-mail<input readOnly value={user?.email ?? ''} /></label></div>
          </Step>
          <Step number={5} title="Дополнительные услуги" note="Пока недоступны">
            {['Парковочное место', 'Шкафчик', 'Бумага, 50 листов'].map(service =>
              <div className="pk-svc" key={service}><b>{service}</b><div className="pk-ctl">
                <button type="button" disabled aria-label={`Убрать: ${service}`}>−</button><output>0</output>
                <button type="button" disabled aria-label={`Добавить: ${service}`}>+</button>
              </div></div>)}
          </Step>
          <Step number={6} title="Способ оплаты">
            <label className="pk-pay"><input type="radio" checked readOnly name="payment" />Без предоплаты</label>
            <label className="pk-pay"><input type="radio" disabled name="payment" />Картой онлайн · пока недоступно</label>
          </Step>
        </>}
      </div>
      <aside className="pk-sum" aria-label="Ваша бронь">
        <p className="eyebrow">Ваша бронь</p>
        <div className="pk-mini"><SpacePlan resources={resources} kind={kind} status={placeStatus} selected={selected?.id} /></div>
        <dl><div><dt>Место</dt><dd>{selected ? resourceLabel(selected) : '—'}</dd></div>
          <div><dt>Дата</dt><dd>{shortDate}</dd></div><div><dt>Время</dt><dd>{timeLabel}</dd></div>
          <div><dt>Длительность</dt><dd>{length > 0 ? `${length} ч` : '—'}</dd></div></dl>
        {warn ? <p className="v5-notice" role="alert">{warn}</p> : unavailable ?
          <p className="v5-notice" role="status">Интервал недоступен для этого места. Измените время или место.</p> :
          <p className="pk-hint">Время указано по Москве.</p>}
        <div className="pk-total" aria-live="polite"><span>Итого</span><b>{total === undefined ? allowed ? '…' : '—' : rubles(total)}</b></div>
        <button type="button" className="btn block" disabled={total === undefined || saving} onClick={proceed}>
          {confirmation ? 'Подтвердить бронь' : 'Забронировать'}</button>
      </aside>
    </div>
    {confirmation && <dialog className="v5-dialog" ref={dialog} aria-labelledby="confirm-title" onCancel={event => { if (saving) event.preventDefault(); }}>
      <div className="modal"><h2 id="confirm-title">Подтвердить бронь?</h2><p>{selected?.name} · {shortDate} · {timeLabel}</p>
        <p className="total">{total === undefined ? '—' : rubles(total)}</p>
        <button type="button" className="btn ghost" disabled={saving} onClick={() => dialog.current?.close()}>Назад</button>
        <button type="button" className="btn" disabled={saving || total === undefined} onClick={() => void book()}>{saving ? 'Сохраняем…' : 'Подтвердить'}</button>
      </div>
    </dialog>}
  </>;
}
