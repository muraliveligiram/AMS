import type { Period } from '@/types';

const inr = new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR', minimumFractionDigits: 2, maximumFractionDigits: 2 });
const number = new Intl.NumberFormat('en-IN', { maximumFractionDigits: 2 });

/** ₹1,23,456.00 */
export const formatINR = (value: number | null | undefined) => inr.format(value ?? 0);
export const formatNumber = (value: number | null | undefined) => number.format(value ?? 0);

export const MONTHS = [
  'January', 'February', 'March', 'April', 'May', 'June',
  'July', 'August', 'September', 'October', 'November', 'December',
] as const;

export const formatPeriod = ({ month, year }: Period) => `${MONTHS[month - 1]} ${year}`;
export const formatShortPeriod = ({ month, year }: Period) => `${MONTHS[month - 1].slice(0, 3)} ${year}`;

/** The calendar month before the current one (owner dashboard default). */
export function previousMonth(today = new Date()): Period {
  const d = new Date(today.getFullYear(), today.getMonth() - 1, 1);
  return { month: d.getMonth() + 1, year: d.getFullYear() };
}

export function currentMonth(today = new Date()): Period {
  return { month: today.getMonth() + 1, year: today.getFullYear() };
}

export function shiftPeriod({ month, year }: Period, delta: number): Period {
  const d = new Date(year, month - 1 + delta, 1);
  return { month: d.getMonth() + 1, year: d.getFullYear() };
}

/** yyyy-MM-dd → { month, year } */
export const periodFromIso = (iso: string): Period => ({ year: Number(iso.slice(0, 4)), month: Number(iso.slice(5, 7)) });
/** { month, year } → yyyy-MM-01 */
export const periodToIso = ({ month, year }: Period) => `${year}-${String(month).padStart(2, '0')}-01`;

/** yyyy-MM-dd → 05 Oct 2026 */
export function formatDate(iso: string | null | undefined) {
  if (!iso) return '—';
  const [y, m, d] = iso.slice(0, 10).split('-').map(Number);
  return new Date(y, m - 1, d).toLocaleDateString('en-IN', { day: '2-digit', month: 'short', year: 'numeric' });
}

export function todayIso() {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

export const PAYMENT_MODES = [
  { value: 'Upi', label: 'UPI' },
  { value: 'BankTransfer', label: 'Bank transfer' },
  { value: 'Cash', label: 'Cash' },
  { value: 'Cheque', label: 'Cheque' },
  { value: 'Card', label: 'Card' },
  { value: 'Other', label: 'Other' },
] as const;

export const paymentModeLabel = (mode: string) => PAYMENT_MODES.find((m) => m.value === mode)?.label ?? mode;
