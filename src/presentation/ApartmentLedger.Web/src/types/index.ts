// DTO types mirroring the ASP.NET Core API contracts.

export type Role = 'Admin' | 'ApartmentAdmin' | 'FlatOwner';
export type SplitMethod = 'Equal' | 'ByArea';

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface PagedQuery {
  page?: number;
  pageSize?: number;
  search?: string;
  sortBy?: string;
  sortDir?: 'asc' | 'desc';
}

export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  traceId?: string;
  errors?: Record<string, string[]>;
}

// Auth
export interface AuthUser {
  id: string;
  fullName: string;
  email: string;
  role: Role;
}
/** Sign in with a mobile number or an email address (exactly one). */
export type LoginCredentials =
  | { phone: string; email?: never; password: string }
  | { email: string; phone?: never; password: string };
export interface AuthResponse {
  accessToken: string;
  accessTokenExpiresAt: string;
  user: AuthUser;
}

// Users
export interface User {
  id: string;
  fullName: string;
  email: string;
  phone: string | null;
  role: Role;
  isActive: boolean;
  createdAt: string;
  ownedFlatCount: number;
  /** Apartments an ApartmentAdmin manages; empty for other roles. */
  apartments: { id: number; name: string }[];
}
/** A flat-owner account offered when assigning an owner to a flat. */
export interface OwnerOption {
  id: string;
  fullName: string;
  email: string;
}
export interface UserQuery extends PagedQuery {
  role?: Role;
  isActive?: boolean;
}
export interface CreateUserInput {
  fullName: string;
  email: string;
  phone?: string | null;
  role: Role;
  password: string;
  apartmentIds: number[];
}
export interface UpdateUserInput {
  fullName: string;
  email: string;
  phone?: string | null;
  role: Role;
  isActive: boolean;
  apartmentIds: number[];
}

// Apartments & flats
export interface Apartment {
  id: number;
  name: string;
  address: string;
  city: string;
  totalFlats: number;
  splitMethod: SplitMethod;
  registeredFlats: number;
  createdAt: string;
}
export interface ApartmentInput {
  name: string;
  address: string;
  city: string;
  totalFlats: number;
  splitMethod: SplitMethod;
}
export interface Flat {
  id: number;
  apartmentId: number;
  flatNumber: string;
  floor: number;
  areaSqFt: number;
  isOccupied: boolean;
  /** yyyy-MM-01: from this month on, the flat pays no common share in months it has no owner. Null = never. */
  excludeWhenUnassignedFrom: string | null;
  currentOwnerId: number | null;
  currentOwnerName: string | null;
  currentOwnerUserId: string | null;
}
export interface FlatInput {
  flatNumber: string;
  floor: number;
  areaSqFt: number;
  isOccupied: boolean;
  excludeWhenUnassignedFrom?: string | null;
}
export interface BulkFlatInput {
  from: number;
  to: number;
  prefix?: string;
  floor?: number | null;
  areaSqFt: number;
  isOccupied: boolean;
  excludeWhenUnassignedFrom?: string | null;
}
export interface BulkFlatResult {
  created: number;
  flats: Flat[];
}

// Owners
export interface FlatOwner {
  id: number;
  flatId: number;
  userId: string;
  userEmail: string;
  ownerName: string;
  phone: string | null;
  email: string | null;
  ownershipStartDate: string;
  ownershipEndDate: string | null;
  isCurrent: boolean;
}
export interface FlatOwnership {
  flatId: number;
  flatNumber: string;
  apartmentId: number;
  current: FlatOwner | null;
  history: FlatOwner[];
}
export interface AssignOwnerInput {
  userId: string;
  ownerName?: string;
  phone?: string;
  email?: string;
  ownershipStartDate: string;
}
export interface UpdateOwnerInput {
  ownerName: string;
  phone?: string | null;
  email?: string | null;
  ownershipStartDate: string;
}

// Categories
export interface Category {
  id: number;
  name: string;
  isActive: boolean;
  isInUse: boolean;
}
export interface CategoryInput {
  name: string;
  isActive: boolean;
}

// Expenses
export interface ApartmentExpense {
  id: number;
  apartmentId: number;
  categoryId: number;
  categoryName: string;
  month: number;
  year: number;
  amount: number;
  expenseDate: string;
  description: string | null;
  billReference: string | null;
  createdBy: string | null;
  createdAt: string;
}
export interface MonthlyApartmentExpenses {
  apartmentId: number;
  apartmentName: string;
  month: number;
  year: number;
  items: ApartmentExpense[];
  total: number;
}
export interface ExpenseLineInput {
  id?: number | null;
  categoryId: number;
  amount: number;
  expenseDate?: string | null;
  description?: string | null;
  billReference?: string | null;
}
export interface SaveMonthlyExpensesInput {
  month: number;
  year: number;
  items: ExpenseLineInput[];
  deletedIds: number[];
}

export interface FlatExpense {
  id: number;
  flatId: number;
  flatNumber: string;
  categoryId: number;
  categoryName: string;
  month: number;
  year: number;
  amount: number;
  description: string | null;
  createdBy: string | null;
  createdAt: string;
}
export interface ApartmentFlatExpenses {
  apartmentId: number;
  month: number;
  year: number;
  items: FlatExpense[];
  total: number;
}
export interface FlatExpenseInput {
  categoryId: number;
  month: number;
  year: number;
  amount: number;
  description?: string | null;
}

// Ledger
export interface CategoryTotal {
  categoryId: number;
  categoryName: string;
  amount: number;
  itemCount: number;
}
export interface LedgerFlatRow {
  flatId: number;
  flatNumber: string;
  floor: number;
  areaSqFt: number;
  ownerName: string | null;
  commonShare: number;
  roundingAdjustment: number;
  flatSpecificTotal: number;
  /** Liters metered this month; null when there is no closing reading. */
  waterLiters: number | null;
  waterCharge: number;
  /** Common share + flat-specific + water. */
  totalDue: number;
  /** No owner this month and set to be excluded: pays no common share, the other flats absorb it. */
  isExcluded: boolean;
}
export interface ApartmentLedger {
  apartmentId: number;
  apartmentName: string;
  splitMethod: SplitMethod;
  month: number;
  year: number;
  flatCount: number;
  totalAreaSqFt: number;
  totalCommonExpense: number;
  totalFlatSpecific: number;
  totalWater: number;
  grandTotal: number;
  water: WaterSummary;
  categoryBreakdown: CategoryTotal[];
  flats: LedgerFlatRow[];
}
export interface WaterSummary {
  tankerCount: number;
  totalCost: number;
  totalLiters: number;
  /** Tanker cost ÷ liters; null when no consumption is recorded. */
  ratePerLiter: number | null;
  totalCharged: number;
  /** Tanker cost not charged to any flat (no consumption recorded). */
  unallocated: number;
  flatsMissingReading: number;
}
export interface FlatWater {
  openingReading: number | null;
  closingReading: number | null;
  liters: number | null;
  charge: number;
  roundingAdjustment: number;
  tankerCount: number;
  totalCost: number;
  totalLiters: number;
  ratePerLiter: number | null;
  text: string | null;
}
export interface ShareFormula {
  splitMethod: SplitMethod;
  totalCommonExpense: number;
  flatCount: number;
  flatAreaSqFt: number;
  totalAreaSqFt: number;
  share: number;
  roundingAdjustment: number;
  text: string;
  isExcluded: boolean;
}
export interface FlatExpenseItem {
  id: number;
  categoryId: number;
  categoryName: string;
  amount: number;
  description: string | null;
}
export interface FlatLedger {
  flatId: number;
  flatNumber: string;
  apartmentId: number;
  apartmentName: string;
  ownerName: string | null;
  month: number;
  year: number;
  totalCommonExpense: number;
  categoryBreakdown: CategoryTotal[];
  shareFormula: ShareFormula;
  commonShare: number;
  flatExpenses: FlatExpenseItem[];
  flatSpecificTotal: number;
  water: FlatWater;
  totalPayable: number;
  payment: FlatPaymentSummary;
}
export interface FlatPaymentSummary {
  /** Unpaid balance carried in from earlier months. */
  previousArrears: number;
  /** Arrears + this month's charges. */
  totalPayable: number;
  amountPaid: number;
  balanceDue: number;
  extraAmount: number;
  status: PaymentStatus;
  payments: { id: number; amount: number; paidOn: string; mode: PaymentMode; reference: string | null }[];
}
export interface MyFlat {
  flatId: number;
  flatNumber: string;
  floor: number;
  areaSqFt: number;
  apartmentId: number;
  apartmentName: string;
  ownershipStartDate: string;
}

// Dashboard
export interface MonthTotal {
  month: number;
  year: number;
  commonExpenses: number;
  flatSpecificExpenses: number;
}
export interface AdminDashboard {
  apartments: number;
  flats: number;
  flatsWithoutOwner: number;
  activeOwners: number;
  activeAdmins: number;
  categories: number;
  recentMonths: MonthTotal[];
}

export interface Period {
  month: number;
  year: number;
}

// Payments
export type PaymentMode = 'Cash' | 'Upi' | 'BankTransfer' | 'Cheque' | 'Card' | 'Other';
export type PaymentStatus = 'NoDues' | 'Unpaid' | 'Partial' | 'Paid' | 'Overpaid';

export interface Payment {
  id: number;
  flatId: number;
  month: number;
  year: number;
  amount: number;
  paidOn: string;
  mode: PaymentMode;
  reference: string | null;
  notes: string | null;
  createdBy: string | null;
  createdAt: string;
}
export interface FlatPaymentRow {
  flatId: number;
  flatNumber: string;
  ownerName: string | null;
  /** Unpaid balance carried in from earlier months. */
  previousArrears: number;
  /** This month's charges only. */
  totalDue: number;
  /** Arrears + this month's charges. */
  totalPayable: number;
  amountPaid: number;
  balanceDue: number;
  extraAmount: number;
  status: PaymentStatus;
  payments: Payment[];
}
export interface MonthlyPayments {
  apartmentId: number;
  apartmentName: string;
  month: number;
  year: number;
  totalPreviousArrears: number;
  totalDue: number;
  totalPayable: number;
  totalCollected: number;
  totalOutstanding: number;
  extraToSpareFund: number;
  spareFundBalance: number;
  flatsPaid: number;
  flatsPartial: number;
  flatsUnpaid: number;
  flats: FlatPaymentRow[];
}
export interface SpareFundEntry {
  month: number;
  year: number;
  flatId: number;
  flatNumber: string;
  previousArrears: number;
  totalDue: number;
  amountPaid: number;
  extraAmount: number;
}
export interface SpareFund {
  apartmentId: number;
  apartmentName: string;
  balance: number;
  entries: SpareFundEntry[];
}
export interface PaymentInput {
  month: number;
  year: number;
  amount: number;
  paidOn: string;
  mode: PaymentMode;
  reference?: string | null;
  notes?: string | null;
}

// Water
export interface WaterTanker {
  id: number;
  tankerCount: number;
  pricePerTanker: number;
  amount: number;
  deliveredOn: string | null;
  description: string | null;
}
export interface WaterReadingRow {
  flatId: number;
  flatNumber: string;
  floor: number;
  ownerName: string | null;
  readingId: number | null;
  openingReading: number | null;
  closingReading: number | null;
  consumption: number | null;
  /** Opening is last month's closing reading, not yet saved for this month. */
  openingCarriedForward: boolean;
  previousClosingReading: number | null;
  charge: number;
}
export interface MonthlyWater {
  apartmentId: number;
  apartmentName: string;
  month: number;
  year: number;
  tankers: WaterTanker[];
  tankerCount: number;
  totalCost: number;
  totalLiters: number;
  ratePerLiter: number | null;
  totalCharged: number;
  unallocated: number;
  flatsMissingReading: number;
  readings: WaterReadingRow[];
}
export interface SaveMonthlyWaterInput {
  month: number;
  year: number;
  tankers: { id: number | null; tankerCount: number; pricePerTanker: number; deliveredOn: string | null; description: string | null }[];
  deletedTankerIds: number[];
  readings: { flatId: number; openingReading: number | null; closingReading: number | null }[];
}
