import type { Availability, Booking, Settings, Space, User } from './types';

let csrfToken = '';
let csrfRequest: Promise<void> | undefined;

export class ApiError extends Error {
  constructor(public status: number, message: string) {
    super(message);
  }
}

async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  const method = init.method ?? 'GET';
  const headers = new Headers(init.headers);
  if (method !== 'GET' && method !== 'HEAD') {
    if (!csrfToken) await refreshCsrf();
    headers.set('X-CSRF-TOKEN', csrfToken);
    headers.set('Content-Type', 'application/json');
  }
  const response = await fetch(path, { ...init, headers, credentials: 'same-origin' });
  if (!response.ok) {
    const problem = await response.json().catch(() => null);
    const details = problem?.errors && Object.values(problem.errors).flat().filter(value => typeof value === 'string').join(' ');
    throw new ApiError(response.status, details || problem?.detail || problem?.title || 'Не удалось выполнить запрос.');
  }
  return response.status === 204 ? undefined as T : response.json();
}

function refreshCsrf() {
  csrfRequest ??= request<{ token: string }>('/api/auth/csrf', { cache: 'no-store' })
    .then(result => { csrfToken = result.token; })
    .finally(() => { csrfRequest = undefined; });
  return csrfRequest;
}

type BookingInput = { resourceId: number; startUtc: string; endUtc: string };
export type Page<T> = { items: T[]; total: number; page: number; pageSize: number };
export type StaffBooking = Booking & { customerName: string };
const json = (method: string, body: object, signal?: AbortSignal) => ({ method, body: JSON.stringify(body), signal });

async function changeSession<T>(action: string, body: object): Promise<T> {
  const result = await request<T>('/api/auth/' + action, json('POST', body));
  csrfToken = '';
  return result;
}

export const api = {
  csrf: refreshCsrf,
  me: () => request<User>('/api/auth/me'),
  settings: () => request<Settings>('/api/settings'),
  spaces: (query: URLSearchParams, signal?: AbortSignal) => request<Page<Space>>('/api/spaces?' + query, { signal }),
  space: (id: string) => request<Space>('/api/spaces/' + encodeURIComponent(id)),
  map: (id: string) => request<{ viewBox: string; resources: Space['resources'] }>('/api/spaces/' + encodeURIComponent(id) + '/map'),
  availability: (query: URLSearchParams, signal?: AbortSignal) => request<Availability>('/api/availability?' + query, { signal }),
  quote: (body: BookingInput, signal?: AbortSignal) => request<{ totalKopecks: number }>('/api/bookings/quote', json('POST', body, signal)),
  book: (body: BookingInput) => request<Booking>('/api/bookings', json('POST', body)),
  bookings: (signal?: AbortSignal) => request<Page<Booking>>('/api/bookings/my?page=1&pageSize=20', { signal }),
  booking: (id: string) => request<Booking>('/api/bookings/' + encodeURIComponent(id)),
  cancel: (id: number) => request<Booking>(`/api/bookings/${id}/cancel`, json('POST', {})),
  staffBookings: (page: number, pageSize: number, signal?: AbortSignal) => request<Page<StaffBooking>>(`/api/staff/bookings?page=${page}&pageSize=${pageSize}`, { signal }),
  staffCancel: (id: number) => request<Booking>(`/api/staff/bookings/${id}/cancel`, json('POST', {})),
  users: (page: number, pageSize: number, signal?: AbortSignal) => request<Page<User>>(`/api/admin/users?page=${page}&pageSize=${pageSize}`, { signal }),
  updateUserRole: (id: string, role: 'Client' | 'Moderator') => request<User>(`/api/admin/users/${encodeURIComponent(id)}/role`, json('PUT', { role })),
  login: (body: { email: string; password: string }) => changeSession<User>('login', body),
  register: (body: { displayName: string; email: string; password: string }) => changeSession<User>('register', body),
  logout: () => changeSession<void>('logout', {}),
  profile: () => request<User>('/api/profile'),
  updateProfile: (displayName: string) => request<User>('/api/profile', json('PUT', { displayName })),
};
