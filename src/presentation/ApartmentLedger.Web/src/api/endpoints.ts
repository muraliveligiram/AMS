import { http } from './client';
import type {
  AdminDashboard, Apartment, ApartmentFlatExpenses, ApartmentInput, ApartmentLedger, AssignOwnerInput, AuthResponse,
  BulkFlatInput, BulkFlatResult, Category, CategoryInput, CreateUserInput, Flat, FlatExpense, FlatExpenseInput, FlatInput,
  FlatLedger, FlatOwnership, LoginCredentials, MonthlyApartmentExpenses, MonthlyPayments, MyFlat, OwnerOption, PagedQuery, PagedResult, Payment, PaymentInput, Period,
  SpareFund, MonthlyWater, SaveMonthlyWaterInput,
  SaveMonthlyExpensesInput, UpdateOwnerInput, UpdateUserInput, User, UserQuery,
} from '@/types';

const data = <T,>(p: Promise<{ data: T }>) => p.then((r) => r.data);

/** GETs a file as a Blob. Error bodies also arrive as Blobs, so they're parsed back into ProblemDetails. */
const blob = (url: string, params: object) =>
  http.get<Blob>(url, { params, responseType: 'blob' }).then(
    (r) => r.data,
    async (error) => {
      const body = error?.response?.data;
      if (body instanceof Blob) {
        try { error.response.data = JSON.parse(await body.text()); } catch { error.response.data = undefined; }
      }
      throw error;
    },
  );

export const authApi = {
  login: (credentials: LoginCredentials) => data(http.post<AuthResponse>('/auth/login', credentials)),
  logout: () => http.post('/auth/logout'),
  changePassword: (currentPassword: string, newPassword: string) =>
    http.post('/auth/change-password', { currentPassword, newPassword }),
};

export const usersApi = {
  list: (q: UserQuery) => data(http.get<PagedResult<User>>('/users', { params: q })),
  ownerOptions: () => data(http.get<OwnerOption[]>('/users/owner-options')),
  create: (input: CreateUserInput) => data(http.post<User>('/users', input)),
  update: (id: string, input: UpdateUserInput) => data(http.put<User>(`/users/${id}`, input)),
  deactivate: (id: string) => data(http.patch<User>(`/users/${id}/deactivate`)),
  activate: (id: string) => data(http.patch<User>(`/users/${id}/activate`)),
  resetPassword: (id: string, newPassword: string) => http.post(`/users/${id}/reset-password`, { newPassword }),
};

export const apartmentsApi = {
  list: (q: PagedQuery) => data(http.get<PagedResult<Apartment>>('/apartments', { params: q })),
  get: (id: number) => data(http.get<Apartment>(`/apartments/${id}`)),
  create: (input: ApartmentInput) => data(http.post<Apartment>('/apartments', input)),
  update: (id: number, input: ApartmentInput) => data(http.put<Apartment>(`/apartments/${id}`, input)),
  remove: (id: number) => http.delete(`/apartments/${id}`),
};

export const flatsApi = {
  list: (apartmentId: number, q: PagedQuery) =>
    data(http.get<PagedResult<Flat>>(`/apartments/${apartmentId}/flats`, { params: q })),
  create: (apartmentId: number, input: FlatInput) => data(http.post<Flat>(`/apartments/${apartmentId}/flats`, input)),
  bulkCreate: (apartmentId: number, input: BulkFlatInput) =>
    data(http.post<BulkFlatResult>(`/apartments/${apartmentId}/flats/bulk`, input)),
  update: (id: number, input: FlatInput) => data(http.put<Flat>(`/flats/${id}`, input)),
  remove: (id: number) => http.delete(`/flats/${id}`),
};

export const ownersApi = {
  get: (flatId: number) => data(http.get<FlatOwnership>(`/flats/${flatId}/owner`)),
  assign: (flatId: number, input: AssignOwnerInput) => data(http.post<FlatOwnership>(`/flats/${flatId}/owner`, input)),
  update: (flatId: number, input: UpdateOwnerInput) => data(http.put<FlatOwnership>(`/flats/${flatId}/owner`, input)),
  end: (flatId: number, ownershipEndDate: string) =>
    data(http.post<FlatOwnership>(`/flats/${flatId}/owner/end`, { ownershipEndDate })),
};

export const categoriesApi = {
  list: (includeInactive = false) => data(http.get<Category[]>('/categories', { params: { includeInactive } })),
  create: (input: CategoryInput) => data(http.post<Category>('/categories', input)),
  update: (id: number, input: CategoryInput) => data(http.put<Category>(`/categories/${id}`, input)),
  remove: (id: number) => http.delete(`/categories/${id}`),
};

export const expensesApi = {
  month: (apartmentId: number, p: Period) =>
    data(http.get<MonthlyApartmentExpenses>(`/apartments/${apartmentId}/expenses`, { params: p })),
  saveMonth: (apartmentId: number, input: SaveMonthlyExpensesInput) =>
    data(http.put<MonthlyApartmentExpenses>(`/apartments/${apartmentId}/expenses`, input)),
};

export const flatExpensesApi = {
  apartmentMonth: (apartmentId: number, p: Period) =>
    data(http.get<ApartmentFlatExpenses>(`/apartments/${apartmentId}/flat-expenses`, { params: p })),
  create: (flatId: number, input: FlatExpenseInput) => data(http.post<FlatExpense>(`/flats/${flatId}/expenses`, input)),
  update: (flatId: number, id: number, input: FlatExpenseInput) =>
    data(http.put<FlatExpense>(`/flats/${flatId}/expenses/${id}`, input)),
  remove: (flatId: number, id: number) => http.delete(`/flats/${flatId}/expenses/${id}`),
};

export const ledgerApi = {
  apartment: (apartmentId: number, p: Period) =>
    data(http.get<ApartmentLedger>(`/apartments/${apartmentId}/ledger`, { params: p })),
  apartmentPdf: (apartmentId: number, p: Period) => blob(`/apartments/${apartmentId}/ledger/pdf`, p),
  flat: (flatId: number, p: Period) => data(http.get<FlatLedger>(`/flats/${flatId}/ledger`, { params: p })),
  flatPdf: (flatId: number, p: Period) => blob(`/flats/${flatId}/ledger/pdf`, p),
  dashboard: () => data(http.get<AdminDashboard>('/dashboard')),
};

export const meApi = {
  flats: () => data(http.get<MyFlat[]>('/me/flats')),
  ledger: (flatId: number | undefined, p: Period) =>
    data(http.get<FlatLedger>('/me/ledger', { params: { flatId, ...p } })),
  ledgerPdf: (flatId: number, p: Period) => blob('/me/ledger/pdf', { flatId, ...p }),
};

export const paymentsApi = {
  month: (apartmentId: number, p: Period) =>
    data(http.get<MonthlyPayments>(`/apartments/${apartmentId}/payments`, { params: p })),
  monthPdf: (apartmentId: number, p: Period) => blob(`/apartments/${apartmentId}/payments/pdf`, p),
  spareFund: (apartmentId: number) => data(http.get<SpareFund>(`/apartments/${apartmentId}/spare-fund`)),
  create: (flatId: number, input: PaymentInput) => data(http.post<Payment>(`/flats/${flatId}/payments`, input)),
  update: (flatId: number, id: number, input: PaymentInput) =>
    data(http.put<Payment>(`/flats/${flatId}/payments/${id}`, input)),
  remove: (flatId: number, id: number) => http.delete(`/flats/${flatId}/payments/${id}`),
};

export const waterApi = {
  month: (apartmentId: number, p: Period) =>
    data(http.get<MonthlyWater>(`/apartments/${apartmentId}/water`, { params: p })),
  saveMonth: (apartmentId: number, input: SaveMonthlyWaterInput) =>
    data(http.put<MonthlyWater>(`/apartments/${apartmentId}/water`, input)),
};
