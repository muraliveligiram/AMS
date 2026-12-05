import { useEffect, useId, useMemo, useState, type ReactNode } from 'react';
import { cn } from './cn';
import { EmptyState, ErrorState } from './EmptyState';
import { Loader } from './Loader';

export interface Column<T> {
  key: string;
  header: ReactNode;
  cell: (row: T) => ReactNode;
  /** Enables sorting. In client mode the value is used to compare rows. */
  sortValue?: (row: T) => string | number | boolean | null | undefined;
  sortable?: boolean;
  /** Text used by the client-side search box. */
  searchValue?: (row: T) => string;
  align?: 'left' | 'right' | 'center';
  className?: string;
  /** Hide on small screens. */
  hideOnMobile?: boolean;
}

export interface SortState {
  sortBy?: string;
  sortDir?: 'asc' | 'desc';
}

/** Server mode: pass the current page of rows plus totals and handle changes in the parent. */
export interface ServerPaging extends SortState {
  page: number;
  pageSize: number;
  totalCount: number;
  search: string;
  onPageChange: (page: number) => void;
  onSearchChange: (search: string) => void;
  onSortChange: (sort: SortState) => void;
}

export interface DataTableProps<T> {
  columns: Column<T>[];
  rows: T[] | undefined;
  rowKey: (row: T) => string | number;
  loading?: boolean;
  error?: string | null;
  onRetry?: () => void;
  emptyTitle?: string;
  emptyDescription?: ReactNode;
  emptyAction?: ReactNode;
  searchPlaceholder?: string;
  /** Hide the search box. */
  searchable?: boolean;
  /** Client-mode page size. */
  pageSize?: number;
  server?: ServerPaging;
  toolbar?: ReactNode;
  footer?: ReactNode;
  caption?: string;
}

/**
 * Sortable, searchable, paginated table. Works fully client-side by default, or in "server" mode
 * where sorting/search/paging are delegated to the API (see `server` prop).
 */
export function DataTable<T>({
  columns, rows, rowKey, loading, error, onRetry, emptyTitle = 'Nothing here yet', emptyDescription, emptyAction,
  searchPlaceholder = 'Search…', searchable = true, pageSize = 10, server, toolbar, footer, caption,
}: DataTableProps<T>) {
  const [clientSearch, setClientSearch] = useState('');
  const [clientSort, setClientSort] = useState<SortState>({});
  const [clientPage, setClientPage] = useState(1);
  const [searchDraft, setSearchDraft] = useState(server?.search ?? '');
  const searchId = useId();

  // Debounce server-side search.
  useEffect(() => {
    if (!server) return;
    if (searchDraft === server.search) return;
    const t = window.setTimeout(() => server.onSearchChange(searchDraft), 300);
    return () => window.clearTimeout(t);
  }, [searchDraft, server]);

  const sort = server ? { sortBy: server.sortBy, sortDir: server.sortDir } : clientSort;

  const processed = useMemo(() => {
    if (server || !rows) return rows ?? [];
    let result = rows;
    const q = clientSearch.trim().toLowerCase();
    if (q) {
      result = result.filter((r) =>
        columns.some((c) => (c.searchValue ? c.searchValue(r) : String(c.sortValue?.(r) ?? '')).toLowerCase().includes(q)),
      );
    }
    const col = columns.find((c) => c.key === clientSort.sortBy);
    if (col?.sortValue) {
      const dir = clientSort.sortDir === 'desc' ? -1 : 1;
      result = [...result].sort((a, b) => {
        const av = col.sortValue!(a);
        const bv = col.sortValue!(b);
        if (av == null) return 1;
        if (bv == null) return -1;
        if (typeof av === 'number' && typeof bv === 'number') return (av - bv) * dir;
        return String(av).localeCompare(String(bv), 'en-IN', { numeric: true }) * dir;
      });
    }
    return result;
  }, [rows, server, clientSearch, clientSort, columns]);

  const totalCount = server ? server.totalCount : processed.length;
  const currentPageSize = server ? server.pageSize : pageSize;
  const totalPages = Math.max(1, Math.ceil(totalCount / currentPageSize));
  const page = Math.min(server ? server.page : clientPage, totalPages);
  const visible = server ? processed : processed.slice((page - 1) * pageSize, page * pageSize);

  const toggleSort = (col: Column<T>) => {
    const next: SortState =
      sort.sortBy !== col.key ? { sortBy: col.key, sortDir: 'asc' }
        : sort.sortDir === 'asc' ? { sortBy: col.key, sortDir: 'desc' }
          : {};
    if (server) server.onSortChange(next);
    else setClientSort(next);
  };

  const setPage = (p: number) => (server ? server.onPageChange(p) : setClientPage(p));

  return (
    <div className="flex flex-col gap-3">
      {(searchable || toolbar) && (
        <div className="flex flex-wrap items-center justify-between gap-2">
          {searchable ? (
            <div className="w-full sm:w-72">
              <label className="sr-only" htmlFor={searchId}>Search</label>
              <input
                id={searchId}
                type="search"
                placeholder={searchPlaceholder}
                value={server ? searchDraft : clientSearch}
                onChange={(e) => {
                  if (server) setSearchDraft(e.target.value);
                  else {
                    setClientSearch(e.target.value);
                    setClientPage(1);
                  }
                }}
                className="h-[38px] w-full rounded-[5px] border border-slate-300 bg-white px-3 text-sm placeholder:text-slate-400 focus:border-brand-400 focus:outline-none focus:ring-2 focus:ring-brand-400/25"
              />
            </div>
          ) : <span />}
          {toolbar && <div className="flex flex-wrap gap-2">{toolbar}</div>}
        </div>
      )}

      {error ? (
        <ErrorState message={error} onRetry={onRetry} />
      ) : loading && !rows ? (
        <Loader />
      ) : visible.length === 0 ? (
        <EmptyState title={emptyTitle} description={emptyDescription} action={emptyAction} />
      ) : (
        <div className="relative overflow-x-auto rounded-lg border border-slate-200">
          {loading && <div className="absolute inset-x-0 top-0 h-0.5 animate-pulse bg-brand-500" aria-hidden="true" />}
          <table className="min-w-full divide-y divide-slate-200 text-sm">
            {caption && <caption className="sr-only">{caption}</caption>}
            <thead className="bg-brand-50">
              <tr>
                {columns.map((c) => {
                  const sortable = c.sortable ?? !!c.sortValue;
                  const active = sort.sortBy === c.key;
                  return (
                    <th
                      key={c.key}
                      scope="col"
                      aria-sort={active ? (sort.sortDir === 'desc' ? 'descending' : 'ascending') : undefined}
                      className={cn(
                        'whitespace-nowrap px-3 py-2.5 text-[10px] font-bold uppercase tracking-[1.1px] text-slate-500',
                        c.align === 'right' ? 'text-right' : c.align === 'center' ? 'text-center' : 'text-left',
                        c.hideOnMobile && 'hidden md:table-cell',
                      )}
                    >
                      {sortable ? (
                        <button type="button" onClick={() => toggleSort(c)} className="inline-flex items-center gap-1 hover:text-slate-900">
                          {c.header}
                          <span aria-hidden="true" className={cn('text-[9px]', active ? 'text-brand-600' : 'text-slate-300')}>
                            {active && sort.sortDir === 'desc' ? '▼' : '▲'}
                          </span>
                        </button>
                      ) : c.header}
                    </th>
                  );
                })}
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100 bg-white">
              {visible.map((row) => (
                <tr key={rowKey(row)} className="hover:bg-brand-50/70">
                  {columns.map((c) => (
                    <td
                      key={c.key}
                      className={cn(
                        'px-3 py-2.5 align-middle text-slate-700',
                        c.align === 'right' ? 'text-right tabular' : c.align === 'center' ? 'text-center' : 'text-left',
                        c.hideOnMobile && 'hidden md:table-cell',
                        c.className,
                      )}
                    >
                      {c.cell(row)}
                    </td>
                  ))}
                </tr>
              ))}
            </tbody>
            {footer && <tfoot className="bg-slate-50 font-semibold">{footer}</tfoot>}
          </table>
        </div>
      )}

      {totalCount > currentPageSize && (
        <nav className="flex flex-wrap items-center justify-between gap-2 text-sm text-slate-600" aria-label="Pagination">
          <span>
            Showing {(page - 1) * currentPageSize + 1}–{Math.min(page * currentPageSize, totalCount)} of {totalCount}
          </span>
          <div className="flex items-center gap-1">
            <button type="button" onClick={() => setPage(page - 1)} disabled={page <= 1}
              className="rounded-md border border-[#e3e9e4] bg-white px-3 py-1.5 font-semibold text-slate-600 hover:border-[#a8bbac] hover:text-brand-700 disabled:opacity-40">
              Previous
            </button>
            <span className="px-2">Page {page} of {totalPages}</span>
            <button type="button" onClick={() => setPage(page + 1)} disabled={page >= totalPages}
              className="rounded-md border border-[#e3e9e4] bg-white px-3 py-1.5 font-semibold text-slate-600 hover:border-[#a8bbac] hover:text-brand-700 disabled:opacity-40">
              Next
            </button>
          </div>
        </nav>
      )}
    </div>
  );
}
