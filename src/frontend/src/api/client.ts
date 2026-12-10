import type {
  Branch,
  BranchDueReport,
  DailyCollection,
  Course,
  Payment,
  Program,
  Reversal,
  StudentDetails,
  StudentListItem,
} from './types';

const BASE_URL = (import.meta.env.VITE_API_BASE_URL ?? 'http://localhost:8080').replace(/\/+$/, '');

/** An API failure already phrased for a cashier to read. */
export class ApiError extends Error {
  constructor(
    message: string,
    public readonly status: number,
  ) {
    super(message);
    this.name = 'ApiError';
  }
}

interface ProblemDetails {
  title?: string;
  detail?: string;
  errors?: Record<string, string[]>;
}

function friendlyStatus(status: number): string {
  switch (status) {
    case 400:
      return 'Some of the details are not valid. Please check and try again.';
    case 404:
      return 'That record no longer exists. Please refresh the page.';
    case 409:
      return 'This was already done. Please refresh the page.';
    case 422:
      return 'This cannot be done right now.';
    case 500:
      return 'Something went wrong on the server. Please try again.';
    default:
      return `The server returned an unexpected response (${status}).`;
  }
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  let response: Response;

  try {
    response = await fetch(`${BASE_URL}${path}`, {
      ...init,
      headers: {
        'Content-Type': 'application/json',
        ...(init?.headers ?? {}),
      },
    });
  } catch {
    // fetch only rejects when the request never reached the server.
    throw new ApiError(
      `Cannot reach the server at ${BASE_URL}. Check that the backend is running.`,
      0,
    );
  }

  if (response.status === 204) {
    return undefined as T;
  }

  const text = await response.text();
  let body: unknown = null;

  if (text) {
    try {
      body = JSON.parse(text);
    } catch {
      body = null;
    }
  }

  if (!response.ok) {
    const problem = body as ProblemDetails | null;

    // Prefer the server's own sentence; it is written for the person reading it.
    let message = problem?.detail ?? problem?.title ?? '';

    if (!message && problem?.errors) {
      message = Object.values(problem.errors).flat().join(' ');
    }

    throw new ApiError(message || friendlyStatus(response.status), response.status);
  }

  return body as T;
}

/** A fresh key per user action, so a retry of the SAME action is not counted twice. */
export function newIdempotencyKey(): string {
  if (typeof crypto !== 'undefined' && 'randomUUID' in crypto) {
    return crypto.randomUUID();
  }

  return `${Date.now()}-${Math.random().toString(16).slice(2)}`;
}

export const api = {
  getBranches: () => request<Branch[]>('/branches'),

  createBranch: (name: string) =>
    request<Branch>('/branches', { method: 'POST', body: JSON.stringify({ name }) }),

  getPrograms: () => request<Program[]>('/programs'),

  createProgram: (name: string, courses: { name: string; fee: number }[]) =>
    request<Program>('/programs', { method: 'POST', body: JSON.stringify({ name, courses }) }),

  updateCourseFee: (courseId: number, fee: number) =>
    request<Course>(`/courses/${courseId}`, { method: 'PATCH', body: JSON.stringify({ fee }) }),

  getStudents: (search?: string, branchId?: number) => {
    const params = new URLSearchParams();
    if (search?.trim()) params.set('search', search.trim());
    if (branchId) params.set('branchId', String(branchId));
    const query = params.toString();
    return request<StudentListItem[]>(`/students${query ? `?${query}` : ''}`);
  },

  getStudent: (studentId: number) => request<StudentDetails>(`/students/${studentId}`),

  enrollStudent: (body: {
    branchId: number;
    programId: number;
    name: string;
    mobile: string;
    courseIds: number[];
    discountPercent: number;
  }) => request<StudentDetails>('/students', { method: 'POST', body: JSON.stringify(body) }),

  takePayment: (
    studentId: number,
    body: { branchId: number; amount: number; receivedAt?: string; cashierName?: string },
    idempotencyKey: string,
  ) =>
    request<Payment>(`/students/${studentId}/payments`, {
      method: 'POST',
      headers: { 'Idempotency-Key': idempotencyKey },
      body: JSON.stringify(body),
    }),

  reversePayment: (paymentId: number, reason: string, idempotencyKey: string) =>
    request<Reversal>(`/payments/${paymentId}/reversal`, {
      method: 'POST',
      headers: { 'Idempotency-Key': idempotencyKey },
      body: JSON.stringify({ reason }),
    }),

  getCollections: (branchId: number, date: string) =>
    request<DailyCollection>(`/branches/${branchId}/collections?date=${date}`),

  getBranchDues: (branchId: number, onlyWithDue: boolean) =>
    request<BranchDueReport>(`/branches/${branchId}/dues?onlyWithDue=${onlyWithDue}`),
};

export { BASE_URL };
