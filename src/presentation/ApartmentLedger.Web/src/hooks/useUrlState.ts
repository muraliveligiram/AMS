import { useCallback, useEffect } from 'react';
import { useSearchParams } from 'react-router-dom';
import type { Period } from '@/types';
import { useApartmentOptions } from './useLookups';

/**
 * Selected apartment kept in the URL (?apartment=ID) so screens are linkable and the choice
 * survives navigation between admin pages. Defaults to the first apartment.
 */
export function useSelectedApartment() {
  const [params, setParams] = useSearchParams();
  const apartments = useApartmentOptions();
  const raw = Number(params.get('apartment'));
  const list = apartments.data ?? [];
  const selected = list.find((a) => a.id === raw) ?? list[0];

  useEffect(() => {
    if (selected && raw !== selected.id) {
      setParams((p) => { p.set('apartment', String(selected.id)); return p; }, { replace: true });
    }
  }, [selected, raw, setParams]);

  const setApartmentId = useCallback(
    (id: number) => setParams((p) => { p.set('apartment', String(id)); return p; }),
    [setParams],
  );

  return { apartments, apartment: selected, apartmentId: selected?.id, setApartmentId };
}

/** Month/year kept in the URL (?month=&year=), falling back to `fallback`. */
export function usePeriodParam(fallback: Period) {
  const [params, setParams] = useSearchParams();
  const month = Number(params.get('month'));
  const year = Number(params.get('year'));
  const valid = month >= 1 && month <= 12 && year >= 2000 && year <= 2100;
  const period: Period = valid ? { month, year } : fallback;

  const setPeriod = useCallback(
    (p: Period) => setParams((s) => { s.set('month', String(p.month)); s.set('year', String(p.year)); return s; }),
    [setParams],
  );
  return [period, setPeriod] as const;
}
