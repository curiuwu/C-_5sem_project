import { FormEvent, useEffect, useId, useRef, useState } from 'react';
import { Link, useLocation, useNavigate, useParams } from 'react-router-dom';
import { api } from './api';
import type { Booking, User } from './types';
import './AccountPages.css';

type AuthMode = 'login' | 'register';

type LocationState = {
  from?: unknown;
};

const money = (kopecks: number) => new Intl.NumberFormat('ru-RU', {
  style: 'currency',
  currency: 'RUB',
  minimumFractionDigits: 0,
  maximumFractionDigits: 2,
}).format(kopecks / 100);

function errorText(error: unknown) {
  return error instanceof Error ? error.message : 'Не удалось выполнить запрос. Попробуйте ещё раз.';
}

function safeDestination(value: unknown) {
  return typeof value === 'string' && /^\/(?![\/\\])/.test(value) && !value.includes('\\') ? value : '/account';
}

function bookingTime(booking: Booking) {
  const timeZone = 'Europe/Moscow';
  const start = new Date(booking.startUtc), end = new Date(booking.endUtc);
  const date = new Intl.DateTimeFormat('ru-RU', { day: 'numeric', month: 'long', year: 'numeric', timeZone }).format(start);
  const time = new Intl.DateTimeFormat('ru-RU', { hour: '2-digit', minute: '2-digit', timeZone });
  return `${date} · ${time.format(start)}–${time.format(end)}`;
}

function bookingStatus(booking: Booking) {
  if (booking.status === 'Cancelled') return 'Отменена';
  if (booking.status === 'Completed') return 'Завершена';
  return 'Подтверждена';
}

export function Auth({ mode, onUser }: { mode: AuthMode; onUser: (user: User) => void }) {
  const navigate = useNavigate();
  const location = useLocation();
  const [pending, setPending] = useState(false);
  const [error, setError] = useState('');
  const title = mode === 'login' ? 'Войдите в Точку' : 'Создайте аккаунт';
  const destination = safeDestination((location.state as LocationState | null)?.from);
  const alternative = mode === 'login' ? '/register' : '/login';
  const alternativeText = mode === 'login' ? 'Зарегистрироваться' : 'Войти';

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (pending) return;
    const data = new FormData(event.currentTarget);
    const email = String(data.get('email') ?? '').trim();
    const password = String(data.get('password') ?? '');
    const displayName = String(data.get('displayName') ?? '').trim();

    if (mode === 'register' && !displayName) {
      setError('Укажите имя.');
      return;
    }

    setPending(true);
    setError('');
    try {
      const user = mode === 'login'
        ? await api.login({ email, password })
        : await api.register({ email, password, displayName });
      onUser(user);
      navigate(destination, { replace: true });
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setPending(false);
    }
  }

  return <main className="stage account-stage">
    <section className="sheet account-sheet" aria-labelledby="auth-title">
      <header className="phead">
        <div>
          <p className="eyebrow">{mode === 'login' ? 'Вход' : 'Регистрация'}</p>
          <h1 id="auth-title">{title}</h1>
        </div>
      </header>
      <form className="authCard" onSubmit={submit}>
        {mode === 'register' && <label className="field">Имя
          <input name="displayName" autoComplete="name" required disabled={pending} />
        </label>}
        <label className="field">{mode === 'login' ? 'Почта или логин' : 'Эл. почта'}
          <input name="email" type={mode === 'login' ? 'text' : 'email'} autoComplete={mode === 'login' ? 'username' : 'email'} required disabled={pending} />
        </label>
        <label className="field">Пароль
          <input name="password" type="password" autoComplete={mode === 'login' ? 'current-password' : 'new-password'} minLength={mode === 'register' ? 10 : undefined} required disabled={pending} />
        </label>
        {mode === 'register' && <p className="account-help">Не менее 10 символов: строчная и заглавная буквы, цифра.</p>}
        {error && <p className="account-error" role="alert" tabIndex={-1}>{error}</p>}
        <button className="btn block" type="submit" disabled={pending}>
          {pending ? 'Подождите…' : mode === 'login' ? 'Войти' : 'Создать аккаунт'}
        </button>
      </form>
      <p className="auth-switch"><Link to={alternative} state={{ from: destination }}>{alternativeText}</Link></p>
    </section>
  </main>;
}

export function Account({ user, onUser }: { user: User; onUser: (user: User) => void }) {
  const [bookings, setBookings] = useState<Booking[] | null>(null);
  const [loadError, setLoadError] = useState('');
  const [displayName, setDisplayName] = useState(user.displayName);
  const [saveState, setSaveState] = useState<'idle' | 'saving' | 'saved' | 'error'>('idle');
  const [saveError, setSaveError] = useState('');

  useEffect(() => {
    const controller = new AbortController();
    api.bookings(controller.signal)
      .then(result => {
        if (!controller.signal.aborted) setBookings(result.items);
      })
      .catch(reason => {
        if (!controller.signal.aborted) setLoadError(errorText(reason));
      });
    return () => controller.abort();
  }, []);

  async function saveProfile(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const name = displayName.trim();
    if (!name) {
      setSaveState('error');
      setSaveError('Укажите имя.');
      return;
    }
    setSaveState('saving');
    setSaveError('');
    try {
      const next = await api.updateProfile(name);
      onUser(next);
      setDisplayName(next.displayName);
      setSaveState('saved');
    } catch (reason) {
      setSaveState('error');
      setSaveError(errorText(reason));
    }
  }

  return <main className="stage account-stage">
    <section className="sheet account-sheet" aria-labelledby="account-title">
      <header className="phead"><div><p className="eyebrow">Личный кабинет</p><h1 id="account-title">Здравствуйте, {user.displayName}</h1></div></header>
      <div className="accountGrid">
        <form className="card profile" onSubmit={saveProfile}>
          <h2>Профиль</h2>
          <label className="field">Имя
            <input value={displayName} onChange={event => { setDisplayName(event.target.value); setSaveState('idle'); }} autoComplete="name" disabled={saveState === 'saving'} required />
          </label>
          <p className="account-email">{user.email}</p>
          {saveState === 'saved' && <p className="account-success" role="status">Имя сохранено.</p>}
          {saveState === 'error' && <p className="account-error" role="alert">{saveError}</p>}
          <button className="btn ghost sm" type="submit" disabled={saveState === 'saving'}>{saveState === 'saving' ? 'Сохраняем…' : 'Сохранить'}</button>
        </form>
        <section aria-label="Мои бронирования">
          {bookings === null && !loadError && <p className="account-loading" role="status">Загружаем бронирования…</p>}
          {loadError && <p className="account-error" role="alert">{loadError}</p>}
          {bookings?.length === 0 && <div className="account-empty"><h2>Бронирований пока нет</h2><p>Выберите пространство, чтобы забронировать место или переговорную.</p><Link className="btn sm" to="/spaces">К пространствам</Link></div>}
          <div className="account-bookings">
            {bookings?.map(booking => <BookingCard key={booking.id} booking={booking} />)}
          </div>
        </section>
      </div>
    </section>
  </main>;
}

function BookingCard({ booking }: { booking: Booking }) {
  return <article className="bookingCard">
    <div>
      <span className={`badge ${booking.status === 'Confirmed' ? 'ok' : ''}`}>{bookingStatus(booking)}</span>
      <h3>{booking.resourceName}</h3>
      <p>{booking.spaceName}</p>
      <p>{bookingTime(booking)}</p>
    </div>
    <div>
      <b>{money(booking.totalKopecks)}</b>
      <Link to={`/bookings/${booking.id}`}>Детали →</Link>
      {booking.canCancel && <Link className="btn danger sm" to={`/bookings/${booking.id}/cancel`}>Отменить</Link>}
    </div>
  </article>;
}

export function BookingDetails({ cancel = false }: { cancel?: boolean }) {
  const { id } = useParams();
  const navigate = useNavigate();
  const titleId = useId();
  const dialog = useRef<HTMLDialogElement>(null);
  const [booking, setBooking] = useState<Booking | null>(null);
  const [error, setError] = useState('');
  const [cancelling, setCancelling] = useState(false);
  const [cancelled, setCancelled] = useState(false);

  useEffect(() => {
    setBooking(null);
    setError('');
    setCancelled(false);
    if (!id) {
      setError('Не указан идентификатор бронирования.');
      return;
    }
    let active = true;
    api.booking(id).then(value => {
      if (active) setBooking(value);
    }).catch(reason => {
      if (active) setError(errorText(reason));
    });
    return () => { active = false; };
  }, [id]);

  const canOpenCancel = cancel && Boolean(booking?.canCancel) && !cancelled;
  useEffect(() => {
    if (canOpenCancel && dialog.current && !dialog.current.open) dialog.current.showModal();
  }, [canOpenCancel]);

  async function confirmCancellation() {
    if (!booking || cancelling) return;
    setCancelling(true);
    setError('');
    try {
      const next = await api.cancel(booking.id);
      setBooking(next);
      setCancelled(true);
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setCancelling(false);
    }
  }

  if (error && !booking) return <main className="stage account-stage"><section className="sheet account-sheet"><p className="account-error" role="alert">{error}</p><Link className="btn ghost sm" to="/account">В кабинет</Link></section></main>;
  if (!booking) return <main className="stage account-stage"><section className="sheet account-sheet"><p className="account-loading" role="status">Загружаем бронь…</p></section></main>;

  const statusLabel = bookingStatus(booking);
  return <main className="stage account-stage">
    <section className="sheet account-sheet">
      <article className="receipt" aria-labelledby={titleId}>
        <span className={`ico ${booking.status === 'Cancelled' ? 'c-red' : 'c-green'}`} aria-hidden="true">{booking.status === 'Cancelled' ? '×' : '✓'}</span>
        <p className="eyebrow">{statusLabel}</p>
        <h1 id={titleId}>{booking.resourceName}</h1>
        <p>{booking.spaceName}</p>
        <p>{bookingTime(booking)} МСК</p>
        <p className="total">{money(booking.totalKopecks)}</p>
        {booking.canCancel && !cancel && <Link className="btn danger sm" to={`/bookings/${booking.id}/cancel`}>Отменить бронь</Link>}
        <Link to="/account">В кабинет</Link>
      </article>
      {error && !canOpenCancel && <p className="account-error account-modal-error" role="alert">{error}</p>}
      {canOpenCancel && <dialog className="v5-dialog" ref={dialog} aria-labelledby="cancel-title" aria-describedby="cancel-description"
        onCancel={event => { event.preventDefault(); if (!cancelling) navigate(`/bookings/${booking.id}`); }}>
        <section className="modal">
          <h2 id="cancel-title">Отменить бронь?</h2>
          <p id="cancel-description">{booking.resourceName} · {booking.spaceName}</p>
          {error && <p className="account-error" role="alert">{error}</p>}
          <button className="btn ghost" type="button" onClick={() => navigate(`/bookings/${booking.id}`)} disabled={cancelling}>Назад</button>
          <button className="btn danger" type="button" onClick={confirmCancellation} disabled={cancelling} autoFocus>{cancelling ? 'Отменяем…' : 'Отменить'}</button>
        </section>
      </dialog>}
      {cancelled && <p className="account-success account-cancelled" role="status">Бронь отменена. Место освобождено.</p>}
    </section>
  </main>;
}
