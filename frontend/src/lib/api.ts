const API_BASE = process.env.NEXT_PUBLIC_API_URL || 'http://localhost:5000';

async function apiFetch<T>(
  path: string,
  options: RequestInit = {}
): Promise<T> {
  const url = `${API_BASE}${path}`;

  const res = await fetch(url, {
    ...options,
    headers: {
      'Content-Type': 'application/json',
      ...options.headers,
    },
    credentials: 'include',
    cache: 'no-store',
  });

  if (!res.ok) {
    let error: { code: string; message: string; fields?: Record<string, string> };
    try {
      error = await res.json();
    } catch {
      error = { code: 'UNKNOWN_ERROR', message: res.statusText };
    }
    throw new ApiError(error.code, error.message, res.status, error.fields);
  }

  if (res.status === 204) return null as T;
  return res.json();
}

export class ApiError extends Error {
  constructor(
    public code: string,
    message: string,
    public status: number,
    public fields?: Record<string, string>
  ) {
    super(message);
  }
}

// Auth
export const auth = {
  register: (data: { email: string; password: string; displayName: string }) =>
    apiFetch('/api/v1/auth/register', { method: 'POST', body: JSON.stringify(data) }),

  login: (data: { email: string; password: string }) =>
    apiFetch<{ userId: string; displayName: string; roles: string[] }>(
      '/api/v1/auth/login', { method: 'POST', body: JSON.stringify(data) }
    ),

  logout: () => apiFetch('/api/v1/auth/logout', { method: 'POST' }),

  me: () => apiFetch<{ userId: string; email: string; displayName: string; roles: string[] }>('/api/v1/auth/me'),

  verifyEmail: (token: string) =>
    apiFetch('/api/v1/auth/verify-email', { method: 'POST', body: JSON.stringify({ token }) }),

  forgotPassword: (email: string) =>
    apiFetch('/api/v1/auth/forgot-password', { method: 'POST', body: JSON.stringify({ email }) }),

  resetPassword: (token: string, newPassword: string) =>
    apiFetch('/api/v1/auth/reset-password', { method: 'POST', body: JSON.stringify({ token, newPassword }) }),
};

// Events
export const events = {
  list: (params?: {
    status?: string;
    eventType?: string;
    dateFrom?: string;
    dateTo?: string;
    location?: string;
    page?: number;
    limit?: number;
  }) => {
    const qs = params ? '?' + new URLSearchParams(Object.entries(params).filter(([, v]) => v != null).map(([k, v]) => [k, String(v)])).toString() : '';
    return apiFetch<EventListResponse>(`/api/v1/events${qs}`);
  },

  myEvents: (page = 1, limit = 20) =>
    apiFetch<EventListResponse>(`/api/v1/events/my?page=${page}&limit=${limit}`),

  get: (id: string) =>
    apiFetch<EventDetail>(`/api/v1/events/${id}`),

  getOrganiser: (id: string) =>
    apiFetch<EventDetail>(`/api/v1/events/${id}/organiser`),

  create: (data: CreateEventData) =>
    apiFetch<EventDetail>('/api/v1/events', { method: 'POST', body: JSON.stringify(data) }),

  update: (id: string, data: Partial<CreateEventData> & { status?: string; entryListVisible?: boolean }) =>
    apiFetch<EventDetail>(`/api/v1/events/${id}`, { method: 'PATCH', body: JSON.stringify(data) }),

  cancel: (id: string, reason?: string) =>
    apiFetch(`/api/v1/events/${id}/cancel`, { method: 'DELETE', body: JSON.stringify({ reason }) }),
};

// Registrations
export const registrations = {
  submit: (eventId: string, data: SubmitRegistrationData) =>
    apiFetch(`/api/v1/events/${eventId}/registrations`, { method: 'POST', body: JSON.stringify(data) }),

  list: (eventId: string, params?: { status?: string; page?: number; limit?: number }) => {
    const qs = params ? '?' + new URLSearchParams(Object.entries(params).filter(([, v]) => v != null).map(([k, v]) => [k, String(v)])).toString() : '';
    return apiFetch<RegistrationListResponse>(`/api/v1/events/${eventId}/registrations${qs}`);
  },

  get: (id: string) => apiFetch<Registration>(`/api/v1/registrations/${id}`),

  update: (id: string, data: { status?: string; startNumber?: number; eventClassId?: string }) =>
    apiFetch(`/api/v1/registrations/${id}`, { method: 'PATCH', body: JSON.stringify(data) }),

  withdraw: (id: string) =>
    apiFetch(`/api/v1/registrations/${id}/withdraw`, { method: 'POST' }),

  exportCsv: (eventId: string) =>
    `${API_BASE}/api/v1/events/${eventId}/registrations/export`,
};

// Results
export const results = {
  get: (eventId: string) =>
    apiFetch<ResultsResponse>(`/api/v1/events/${eventId}/results`),

  getDraft: (eventId: string) =>
    apiFetch<ResultsResponse>(`/api/v1/events/${eventId}/results/draft`),

  save: (eventId: string, data: { resultType: string; rows: ResultRow[] }) =>
    apiFetch(`/api/v1/events/${eventId}/results`, { method: 'PUT', body: JSON.stringify(data) }),

  publish: (eventId: string) =>
    apiFetch(`/api/v1/events/${eventId}/results/publish`, { method: 'POST' }),
};

// Types
export interface EventSummary {
  id: string;
  name: string;
  eventType: string;
  status: string;
  startsAt: string;
  endsAt: string | null;
  venueName: string;
  venueAddress: string;
  confirmedCount: number;
  maxCapacity: number;
}

export interface EventDetail extends EventSummary {
  description: string | null;
  timezone: string;
  waitlistEnabled: boolean;
  entryListVisible: boolean;
  registrationOpensAt: string | null;
  registrationClosesAt: string | null;
  cancelledReason: string | null;
  createdAt: string;
  classes: EventClass[];
  customFields: CustomField[];
  entryList: EntryListItem[] | null;
}

export interface EventClass {
  id: number;
  name: string;
  description: string | null;
  sortOrder: number;
}

export interface CustomField {
  id: number;
  fieldKey: string;
  label: string;
  fieldType: string;
  isRequired: boolean;
  sortOrder: number;
}

export interface EntryListItem {
  id: string;
  displayName: string;
  startNumber: number | null;
  className: string;
  vehicleMake: string;
  vehicleModel: string;
  vehicleYear: number;
}

export interface EventListResponse {
  items: EventSummary[];
  total: number;
  page: number;
  limit: number;
  totalPages: number;
}

export interface Registration {
  id: string;
  eventId: string | null;
  status: string;
  startNumber: number | null;
  vehicleMake: string;
  vehicleModel: string;
  vehicleYear: number;
  engineCc: number;
  driveConfig: string;
  submittedAt: string;
  statusChangedAt: string;
  participant: { id: string; displayName: string } | null;
  eventClass: { id: number; name: string } | null;
}

export interface RegistrationListResponse {
  items: Registration[];
  counts: {
    pending: number;
    confirmed: number;
    waitlisted: number;
    rejected: number;
    withdrawn: number;
  };
  total: number;
  page: number;
  limit: number;
}

export interface ResultsResponse {
  eventId: string;
  publishedAt: string | null;
  classes: {
    className: string;
    results: ResultRowResponse[];
  }[];
  overall: ResultRowResponse[];
}

export interface ResultRowResponse {
  rank: number | null;
  overallRank: number | null;
  startNumber: number | null;
  displayName: string;
  vehicleSummary: string;
  flag: string;
  timeMs: number | null;
  score: number | null;
}

export interface ResultRow {
  registrationId: string;
  flag: string;
  timeMs?: number;
  score?: number;
}

export interface CreateEventData {
  name: string;
  eventType: string;
  description?: string;
  venueName: string;
  venueAddress: string;
  timezone: string;
  startsAt: string;
  endsAt?: string;
  maxCapacity: number;
  waitlistEnabled?: boolean;
  registrationOpensAt?: string;
  registrationClosesAt?: string;
  classes: { name: string; description?: string; sortOrder?: number }[];
  customFields?: { fieldKey: string; label: string; fieldType: string; isRequired?: boolean }[];
}

export interface SubmitRegistrationData {
  eventClassId: string;
  vehicleMake: string;
  vehicleModel: string;
  vehicleYear: number;
  engineCc: number;
  driveConfig: string;
  customFieldValues?: Record<string, string | number | boolean>;
}

export function formatTime(ms: number): string {
  const minutes = Math.floor(ms / 60000);
  const seconds = Math.floor((ms % 60000) / 1000);
  const millis = ms % 1000;
  return `${minutes}:${String(seconds).padStart(2, '0')}.${String(millis).padStart(3, '0')}`;
}

export function statusLabel(status: string): string {
  const labels: Record<string, string> = {
    draft: 'Draft',
    published: 'Published',
    registration_open: 'Registration Open',
    registrationopen: 'Registration Open',
    registration_closed: 'Registration Closed',
    registrationclosed: 'Registration Closed',
    results_published: 'Results Published',
    resultspublished: 'Results Published',
    cancelled: 'Cancelled',
    pending: 'Pending',
    confirmed: 'Confirmed',
    waitlisted: 'Waitlisted',
    rejected: 'Rejected',
    withdrawn: 'Withdrawn',
  };
  return labels[status.toLowerCase()] || status;
}
