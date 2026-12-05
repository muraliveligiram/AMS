import { useQuery } from '@tanstack/react-query';
import { apartmentsApi, categoriesApi, flatsApi } from '@/api/endpoints';

export const queryKeys = {
  apartments: ['apartments'] as const,
  apartmentLookup: ['apartments', 'lookup'] as const,
  categories: (includeInactive: boolean) => ['categories', { includeInactive }] as const,
  flatsLookup: (apartmentId: number) => ['flats', apartmentId, 'lookup'] as const,
};

/** All apartments for dropdowns (small list – first 200). */
export function useApartmentOptions() {
  return useQuery({
    queryKey: queryKeys.apartmentLookup,
    queryFn: () => apartmentsApi.list({ page: 1, pageSize: 200, sortBy: 'name' }).then((r) => r.items),
    staleTime: 60_000,
  });
}

export function useCategories(includeInactive = false) {
  return useQuery({
    queryKey: queryKeys.categories(includeInactive),
    queryFn: () => categoriesApi.list(includeInactive),
    staleTime: 60_000,
  });
}

/** All flats of an apartment for dropdowns. */
export function useFlatOptions(apartmentId: number | undefined) {
  return useQuery({
    queryKey: queryKeys.flatsLookup(apartmentId ?? 0),
    queryFn: () => flatsApi.list(apartmentId!, { page: 1, pageSize: 200 }).then((r) => r.items),
    enabled: !!apartmentId,
    staleTime: 30_000,
  });
}
