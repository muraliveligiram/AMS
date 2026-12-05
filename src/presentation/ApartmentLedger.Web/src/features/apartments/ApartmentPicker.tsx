import { Link } from 'react-router-dom';
import { Select } from '@/components/ui';
import { isFullAdmin, useAuth } from '@/hooks/useAuth';
import type { Apartment } from '@/types';

/** Apartment dropdown used across admin screens. */
export function ApartmentPicker({
  apartments, value, onChange, loading,
}: { apartments: Apartment[] | undefined; value: number | undefined; onChange: (id: number) => void; loading?: boolean }) {
  const { user } = useAuth();
  if (!loading && apartments && apartments.length === 0) {
    return isFullAdmin(user) ? (
      <p className="text-sm text-slate-600">
        No apartments yet. <Link to="/admin/apartments" className="font-medium text-brand-700 hover:underline">Create one first.</Link>
      </p>
    ) : (
      <p className="text-sm text-slate-600">No apartments are assigned to you yet. Ask the administrator to assign one.</p>
    );
  }
  return (
    <Select
      label="Apartment"
      value={value ?? ''}
      onChange={(e) => onChange(Number(e.target.value))}
      disabled={loading}
      options={(apartments ?? []).map((a) => ({ value: a.id, label: `${a.name} · ${a.city}` }))}
      placeholder={loading ? 'Loading…' : undefined}
      containerClassName="min-w-[240px]"
    />
  );
}
