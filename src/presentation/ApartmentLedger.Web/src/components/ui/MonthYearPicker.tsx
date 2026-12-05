import { useId } from 'react';
import type { Period } from '@/types';
import { MONTHS, shiftPeriod } from '@/utils/format';
import { cn } from './cn';

export interface MonthYearPickerProps {
  value: Period;
  onChange: (value: Period) => void;
  label?: string;
  /** Latest selectable period (e.g. current month). */
  max?: Period;
  minYear?: number;
  className?: string;
}

const key = (p: Period) => p.year * 12 + p.month;

export function MonthYearPicker({ value, onChange, label = 'Period', max, minYear = 2015, className }: MonthYearPickerProps) {
  const id = useId();
  const maxYear = max?.year ?? new Date().getFullYear() + 1;
  const years = Array.from({ length: maxYear - minYear + 1 }, (_, i) => maxYear - i);
  const next = shiftPeriod(value, 1);
  const prev = shiftPeriod(value, -1);
  const canNext = !max || key(next) <= key(max);
  const canPrev = prev.year >= minYear;

  const change = (p: Period) => onChange(max && key(p) > key(max) ? max : p);

  return (
    <fieldset className={cn('flex flex-col gap-1', className)}>
      <legend className="mb-1 text-[13px] font-semibold text-slate-600">{label}</legend>
      <div className="flex items-center gap-1">
        <button
          type="button"
          onClick={() => change(prev)}
          disabled={!canPrev}
          className="flex h-10 w-9 items-center justify-center rounded-[5px] border border-slate-300 bg-white text-slate-600 hover:border-[#a8bbac] hover:text-brand-700 disabled:opacity-40"
          aria-label="Previous month"
        >
          ‹
        </button>
        <label htmlFor={`${id}-m`} className="sr-only">Month</label>
        <select
          id={`${id}-m`}
          value={value.month}
          onChange={(e) => change({ ...value, month: Number(e.target.value) })}
          className="h-10 rounded-[5px] border border-slate-300 bg-white px-2 text-sm text-slate-700 focus:border-brand-400 focus:outline-none focus:ring-2 focus:ring-brand-400/25"
        >
          {MONTHS.map((m, i) => (
            <option key={m} value={i + 1} disabled={!!max && key({ month: i + 1, year: value.year }) > key(max)}>
              {m}
            </option>
          ))}
        </select>
        <label htmlFor={`${id}-y`} className="sr-only">Year</label>
        <select
          id={`${id}-y`}
          value={value.year}
          onChange={(e) => change({ ...value, year: Number(e.target.value) })}
          className="h-10 rounded-[5px] border border-slate-300 bg-white px-2 text-sm text-slate-700 focus:border-brand-400 focus:outline-none focus:ring-2 focus:ring-brand-400/25"
        >
          {years.map((y) => (
            <option key={y} value={y}>{y}</option>
          ))}
        </select>
        <button
          type="button"
          onClick={() => change(next)}
          disabled={!canNext}
          className="flex h-10 w-9 items-center justify-center rounded-[5px] border border-slate-300 bg-white text-slate-600 hover:border-[#a8bbac] hover:text-brand-700 disabled:opacity-40"
          aria-label="Next month"
        >
          ›
        </button>
      </div>
    </fieldset>
  );
}
