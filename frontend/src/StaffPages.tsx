import { useEffect, useRef, useState } from 'react';
import { Navigate } from 'react-router-dom';
import { ApiError, api, type StaffBooking } from './api';
import type { Role, User } from './types';
import './StaffPages.css';

const pageSize = 12;
const roleLabel: Record<Role, string> = { Client: 'Пользователь', Moderator: 'Модератор', Admin: 'Администратор' };
const bookingLabel = { Confirmed: 'Подтверждена', Cancelled: 'Отменена', Completed: 'Завершена' };

function errorText(reason: unknown) {
  if (reason instanceof ApiError && reason.status === 401) return 'Сессия завершена. Войдите в аккаунт заново.';
  if (reason instanceof ApiError && reason.status === 403) return 'У вас нет прав для этого действия.';
  return reason instanceof Error ? reason.message : 'Не удалось выполнить запрос.';
}
function time(value: string) {
  return new Intl.DateTimeFormat('ru-RU', { timeZone: 'Europe/Moscow', dateStyle: 'medium', timeStyle: 'short' }).format(new Date(value));
}
function AccessDenied({ text }: { text: string }) {
  return <main className="stage"><section className="sheet staff-shell"><h1>Нет доступа</h1><p className="staff-muted">{text}</p></section></main>;
}
function Pager({ page, total, onChange }: { page: number; total: number; onChange: (page: number) => void }) {
  const pages = Math.max(1, Math.ceil(total / pageSize));
  return <nav className="staff-pager" aria-label="Страницы списка"><button className="btn sm ghost" disabled={page === 1} onClick={() => onChange(page - 1)}>← Назад</button><span>{page} / {pages}</span><button className="btn sm ghost" disabled={page === pages} onClick={() => onChange(page + 1)}>Вперёд →</button></nav>;
}
function CancelDialog({ booking, busy, error, onClose, onConfirm }: { booking?: StaffBooking; busy: boolean; error: string; onClose: () => void; onConfirm: () => void }) {
  const dialog = useRef<HTMLDialogElement>(null); const cancel = useRef<HTMLButtonElement>(null);
  useEffect(() => {
    if (booking && !dialog.current?.open) dialog.current?.showModal();
    if (!booking && dialog.current?.open) dialog.current.close();
    if (booking) requestAnimationFrame(() => cancel.current?.focus());
  }, [booking]);
  function close() { if (!busy) dialog.current?.close(); }
  return <dialog className="staff-dialog" ref={dialog} onCancel={event => { event.preventDefault(); close(); }} onClose={onClose}>
    {booking && <><h2>Отменить бронь?</h2><p>Бронь {booking.customerName} на «{booking.resourceName}» будет отменена, а место станет доступным.</p>{error && <p className="account-error" role="alert">{error}</p>}<div className="staff-dialog-actions"><button ref={cancel} className="btn ghost" disabled={busy} onClick={close}>Назад</button><button className="btn danger" disabled={busy} onClick={onConfirm}>{busy ? 'Отменяем…' : 'Отменить'}</button></div></>}
  </dialog>;
}

export function Moderation({ user }: { user?: User }) {
  const [page, setPage] = useState(1); const [items, setItems] = useState<StaffBooking[] | null>(null); const [total, setTotal] = useState(0); const [error, setError] = useState(''); const [selected, setSelected] = useState<StaffBooking>(); const [dialogError, setDialogError] = useState(''); const [cancelling, setCancelling] = useState(false);
  useEffect(() => {
    if (!user || user.role === 'Client') return;
    const controller = new AbortController(); setItems(null); setError('');
    api.staffBookings(page, pageSize, controller.signal).then(result => { if (!controller.signal.aborted) { setItems(result.items); setTotal(result.total); } }).catch(reason => { if (!controller.signal.aborted) { setError(errorText(reason)); setItems([]); } });
    return () => controller.abort();
  }, [page, user?.role]);
  if (!user) return <Navigate to="/login" replace />;
  if (user.role === 'Client') return <AccessDenied text="Управление бронированиями доступно модераторам и администраторам."/>;
  async function cancel() {
    if (!selected) return; setCancelling(true); setDialogError('');
    try { await api.staffCancel(selected.id); setItems(current => current?.map(item => item.id === selected.id ? { ...item, status: 'Cancelled', canCancel: false } : item) ?? null); setSelected(undefined); }
    catch (reason) { setDialogError(errorText(reason)); } finally { setCancelling(false); }
  }
  return <main className="stage"><section className="sheet staff-shell"><div className="phead"><div><p className="eyebrow">Модерация</p><h1>Все бронирования</h1><p className="lead">Проверяйте записи гостей и отменяйте будущие бронирования.</p></div></div>{error && <p className="account-error" role="alert">{error}</p>}{items === null ? <p className="account-loading" role="status">Загружаем бронирования…</p> : items.length === 0 ? <p className="account-empty">Бронирований на этой странице нет.</p> : <><table className="staff-table"><thead><tr><th scope="col">Гость и место</th><th scope="col">Время</th><th scope="col">Статус</th><th scope="col">Действие</th></tr></thead><tbody>{items.map(booking => <tr key={booking.id}><td><b>{booking.customerName}</b><small>{booking.resourceName} · {booking.spaceName}</small></td><td>{time(booking.startUtc)}</td><td><i className={`staff-status ${booking.status}`}>{bookingLabel[booking.status]}</i></td><td>{booking.canCancel ? <button className="btn sm danger" onClick={() => { setDialogError(''); setSelected(booking); }}>Отменить</button> : '—'}</td></tr>)}</tbody></table><Pager page={page} total={total} onChange={setPage}/></>}</section><CancelDialog booking={selected} busy={cancelling} error={dialogError} onClose={() => setSelected(undefined)} onConfirm={() => void cancel()}/></main>;
}

export function Admin({ user }: { user?: User }) {
  const [page, setPage] = useState(1); const [items, setItems] = useState<User[] | null>(null); const [total, setTotal] = useState(0); const [error, setError] = useState(''); const [notice, setNotice] = useState(''); const [pending, setPending] = useState<string>();
  useEffect(() => {
    if (user?.role !== 'Admin') return;
    const controller = new AbortController(); setItems(null); setError(''); setNotice('');
    api.users(page, pageSize, controller.signal).then(result => { if (!controller.signal.aborted) { setItems(result.items); setTotal(result.total); } }).catch(reason => { if (!controller.signal.aborted) { setError(errorText(reason)); setItems([]); } });
    return () => controller.abort();
  }, [page, user?.role]);
  if (!user) return <Navigate to="/login" replace />;
  if (user.role !== 'Admin') return <AccessDenied text="Управление аккаунтами доступно только администраторам."/>;
  async function changeRole(account: User, role: 'Client' | 'Moderator') {
    setPending(account.id); setError(''); setNotice('');
    try { const next = await api.updateUserRole(account.id, role); setItems(current => current?.map(item => item.id === next.id ? next : item) ?? null); setNotice(`Роль «${next.displayName}» обновлена: ${roleLabel[next.role]}.`); }
    catch (reason) { setError(errorText(reason)); } finally { setPending(undefined); }
  }
  return <main className="stage"><section className="sheet staff-shell"><div className="phead"><div><p className="eyebrow">Администрирование</p><h1>Аккаунты</h1><p className="lead">Назначайте роль пользователя или модератора. Администраторов можно назначить только локально.</p></div></div>{error && <p className="account-error" role="alert">{error}</p>}{notice && <p className="account-success" role="status">{notice}</p>}{items === null ? <p className="account-loading" role="status">Загружаем аккаунты…</p> : items.length === 0 ? <p className="account-empty">Аккаунтов на этой странице нет.</p> : <><table className="staff-table"><thead><tr><th scope="col">Аккаунт</th><th scope="col">Эл. почта</th><th scope="col">Роль</th><th scope="col">Действие</th></tr></thead><tbody>{items.map(account => <tr key={account.id}><td><b>{account.displayName}</b>{account.id === user.id && <small>Ваш аккаунт</small>}</td><td>{account.email}</td><td><i className={`staff-role ${account.role}`}>{roleLabel[account.role]}</i></td><td>{account.role === 'Admin' ? <small className="staff-muted">Недоступно</small> : <select aria-label={`Роль ${account.displayName}`} value={account.role} disabled={pending === account.id} onChange={event => void changeRole(account, event.target.value as 'Client' | 'Moderator')}><option value="Client">Пользователь</option><option value="Moderator">Модератор</option></select>}</td></tr>)}</tbody></table><Pager page={page} total={total} onChange={setPage}/></>}</section></main>;
}
