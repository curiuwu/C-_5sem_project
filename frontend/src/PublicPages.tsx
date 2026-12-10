import { useEffect, useMemo, useRef, useState } from 'react';
import { Link, NavLink, useSearchParams } from 'react-router-dom';
import { api } from './api';
import type { Space, User } from './types';
import './PublicPages.css';

type LoadState<T> = { value?: T; error: string; loading: boolean };

function useSpaces(query: URLSearchParams): LoadState<{ items: Space[]; total: number }> {
  const [state, setState] = useState<LoadState<{ items: Space[]; total: number }>>({ loading: true, error: '' });
  const key = query.toString();
  useEffect(() => {
    const controller = new AbortController();
    setState({ loading: true, error: '' });
    api.spaces(query, controller.signal)
      .then(value => { if (!controller.signal.aborted) setState({ value, loading: false, error: '' }); })
      .catch(error => { if (!controller.signal.aborted) setState({ loading: false, error: error.message }); });
    return () => controller.abort();
  }, [key]);
  return state;
}

export function Header({ user, onLogout }: { user?: User; onLogout: () => void }) {
  return <header className="topbar">
    <Link className="brand" to="/"><i />ТОЧКА</Link>
    <nav className="topnav" aria-label="Основная навигация">
      <NavLink to="/" end><svg viewBox="0 0 24 24" aria-hidden="true"><path d="m3 10 9-7 9 7v10H3zM9 20v-6h6v6" /></svg>Главная</NavLink>
      <NavLink to="/spaces"><svg viewBox="0 0 24 24" aria-hidden="true"><rect x="3" y="3" width="7" height="7" rx="1" /><rect x="14" y="3" width="7" height="7" rx="1" /><rect x="3" y="14" width="7" height="7" rx="1" /><rect x="14" y="14" width="7" height="7" rx="1" /></svg>Пространства</NavLink>
      {user && user.role !== 'Client' && <NavLink to="/moderation">Модерация</NavLink>}
      {user?.role === 'Admin' && <NavLink to="/admin">Администрирование</NavLink>}
    </nav>
    <div className="right">
      {user ? <>
        <Link className="me" to="/account" aria-label="Личный кабинет">
          <span className="avatar">{user.displayName.slice(0, 1).toUpperCase()}</span><span><b>{user.displayName}</b><small>{user.role === 'Client' ? 'Пользователь' : user.role === 'Moderator' ? 'Модератор' : 'Администратор'}</small></span>
        </Link>
        <button type="button" className="btn sm ghost" onClick={onLogout}>Выйти</button>
      </> : <>
        <Link className="btn sm ghost" to="/login">Войти</Link>
        <Link className="btn sm ghost" to="/register">Регистрация</Link>
      </>}
    </div>
  </header>;
}

function Icon({ space }: { space: Space }) {
  const meeting = space.kind === 'MeetingRoom';
  const focus = space.imageUrl.includes('focus') || space.name.toLocaleLowerCase('ru') === 'фокус';
  return <span className={`ico ${meeting ? 'c-violet' : focus ? 'c-green' : 'c-orange'}`} aria-hidden="true">
    <svg viewBox="0 0 24 24">{meeting ? <><rect x="4" y="5" width="16" height="11" rx="2" /><path d="M12 16v4m-4 0h8" /></> :
      focus ? <><circle cx="12" cy="12" r="7" /><circle cx="12" cy="12" r="2.5" /></> :
        <><rect x="3" y="5" width="18" height="10" rx="2" /><path d="M6 15v5m12-5v5M9 8h6" /></>}</svg>
  </span>;
}
function SpaceTile({ space }: { space: Space }) {
  return <Link className="tile big" to={`/spaces/${space.id}`}>
    <Icon space={space} />
    <div><span className="tl">{space.name}</span><span className="meta">{space.description}<br/>до {space.capacity} чел. · от {money(space.minHourlyRateKopecks)}/ч</span></div>
  </Link>;
}
const money = (kopecks: number) => new Intl.NumberFormat('ru-RU', { style: 'currency', currency: 'RUB', minimumFractionDigits: 0, maximumFractionDigits: 2 }).format(kopecks / 100);

export function Home() {
  const query = useMemo(() => new URLSearchParams({ page: '1', pageSize: '3', sort: 'name' }), []);
  const spaces = useSpaces(query);
  const gallery = [
    ['/images/loft.svg', 'Лофт'], ['/images/meeting.svg', 'Переговорная'], ['/images/focus.svg', 'Фокус'],
    ['/images/loft.svg', 'Рабочая зона'], ['/images/meeting.svg', 'Встреча'], ['/images/focus.svg', 'Тихая зона'],
  ];
  const track = useRef<HTMLDivElement>(null);
  const [slide, setSlide] = useState(0);
  function move(direction: number) {
    const next = Math.max(0, Math.min(gallery.length - 1, slide + direction));
    setSlide(next); track.current?.children[next]?.scrollIntoView({ behavior: 'smooth', block: 'nearest', inline: 'start' });
  }
  return <>
    <div className="phead"><div><p className="eyebrow">Добро пожаловать</p><h1>Главная</h1></div></div>
    <div className="hero"><section className="heroCard"><div><p className="eyebrow" style={{ color: '#BFC3E6' }}>Коворкинг в центре города</p><h1 style={{ marginTop: 14 }}>Место для<br/><em>ваших идей.</em></h1></div><div><p>Рабочие места и переговорные, которые легко забронировать.</p><Link className="btn" to="/spaces" style={{ marginTop: 22 }}>Выбрать пространство →</Link></div></section><section className="introCard"><p className="eyebrow">Выберите свой ритм</p><h2>В «Точке» спокойно<br/><em>делать важное.</em></h2></section></div>
    <p className="sect">Пространства <span className="cnt">{spaces.value?.total ?? '—'}</span></p>
    {spaces.loading ? <p className="eyebrow">Загружаем пространства…</p> : spaces.error ? <p className="warn">{spaces.error}</p> : <div className="tiles spaceTiles">{spaces.value?.items.map(space => <SpaceTile key={space.id} space={space}/>)}</div>}
    <p className="sect">Галерея <span className="cnt">{gallery.length}</span></p>
    <div className="carousel"><div className="carTrack" ref={track}>{gallery.map(([image, title], index) => <figure className="slide" key={`${title}-${index}`}><img className="ph" src={image} alt={`Иллюстрация: ${title}`}/><figcaption>{title}</figcaption></figure>)}</div><p className="carCount">{slide + 1} / {gallery.length}</p><button className="car-btn prev" type="button" aria-label="Назад" onClick={() => move(-1)} disabled={slide === 0}>‹</button><button className="car-btn next" type="button" aria-label="Вперёд" onClick={() => move(1)} disabled={slide === gallery.length - 1}>›</button></div>
  </>;
}

export function Catalog() {
  const [params, setParams] = useSearchParams();
  const query = new URLSearchParams(params); query.set('page', '1'); query.set('pageSize', '12');
  const spaces = useSpaces(query);
  const maxRate = params.get('maxHourlyRateKopecks') ?? '';
  const rateOptions = new Set(['25000', '35000', '120000']);
  function change(name: string, value: string) { const next = new URLSearchParams(params); value ? next.set(name, value) : next.delete(name); setParams(next); }
  return <>
    <div className="phead"><div><p className="eyebrow">Пространства</p><h1>Найдите своё место</h1></div><span className="chip">{spaces.value?.total ?? '—'} пространства</span></div>
    <div className="filters">
      <input aria-label="Поиск" placeholder="Название или тип пространства" value={params.get('search') ?? ''} onChange={event => change('search', event.target.value)}/>
      <select aria-label="Формат" value={params.get('kind') ?? ''} onChange={event => change('kind', event.target.value)}><option value="">Все форматы</option><option value="OpenSpace">Рабочие места</option><option value="MeetingRoom">Переговорные</option></select>
      <select aria-label="Вместимость" value={params.get('minCapacity') ?? ''} onChange={event => change('minCapacity', event.target.value)}><option value="">Любая вместимость</option><option value="1">от 1 человека</option><option value="4">от 4 человек</option><option value="8">от 8 человек</option></select>
      <select aria-label="Максимальная цена" value={maxRate} onChange={event => change('maxHourlyRateKopecks', event.target.value)}><option value="">Любая цена</option>{maxRate && !rateOptions.has(maxRate) && <option value={maxRate}>до {new Intl.NumberFormat('ru-RU').format(Number(maxRate) / 100)} ₽/ч</option>}<option value="25000">до 250 ₽/ч</option><option value="35000">до 350 ₽/ч</option><option value="120000">до 1 200 ₽/ч</option></select>
      <input aria-label="Оснащение" placeholder="Оснащение" value={params.get('amenity') ?? ''} onChange={event => change('amenity', event.target.value)}/>
      <select aria-label="Сортировка" value={params.get('sort') ?? ''} onChange={event => change('sort', event.target.value)}><option value="">Сортировка</option><option value="priceAsc">Сначала дешевле</option><option value="priceDesc">Сначала дороже</option><option value="name">По названию</option></select>
    </div>
    {spaces.loading ? <p className="eyebrow">Загружаем пространства…</p> : spaces.error ? <p className="warn">{spaces.error}</p> : !spaces.value?.items.length ? <p className="hint">По вашему запросу ничего не найдено.</p> : <div className="spaceCards">{spaces.value.items.map(space => <article className="spaceCard" key={space.id}><div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}><Icon space={space}/><span className="chip">до {space.capacity} чел.</span></div><div><p className="eyebrow">{space.kind === 'MeetingRoom' ? 'Переговорная' : 'Открытое пространство'}</p><h2 style={{ marginTop: 6 }}>{space.name}</h2></div><p>{space.description}</p><div className="chips">{space.amenities.slice(0, 2).map(amenity => <span className="chip" key={amenity}>{amenity}</span>)}<span className="chip">от {money(space.minHourlyRateKopecks)}/ч</span></div><Link className="go" to={`/spaces/${space.id}`}>Подробнее <span>→</span></Link></article>)}</div>}
  </>;
}
