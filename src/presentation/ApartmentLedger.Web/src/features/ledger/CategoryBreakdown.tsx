import type { CategoryTotal } from '@/types';
import { formatINR } from '@/utils/format';

// Sage / lavender / peach palette from the BlockLedger theme.
const palette = ['#658c73', '#82749b', '#d78c66', '#92ae98', '#b3a6c9', '#e8b598', '#456b55', '#c4d6c8'];

/** Category-wise list of common expenses with proportional bars. */
export function CategoryBreakdown({ items, total }: { items: CategoryTotal[]; total: number }) {
  if (items.length === 0) return <p className="text-sm text-slate-500">No common expenses recorded for this month.</p>;
  return (
    <div>
      <div className="mb-4 flex h-2.5 overflow-hidden rounded-full bg-brand-50" aria-hidden="true">
        {items.map((c, i) => (
          <div key={c.categoryId} style={{ width: `${(c.amount / total) * 100}%`, background: palette[i % palette.length] }} />
        ))}
      </div>
      <table className="w-full text-sm">
        <caption className="sr-only">Common expenses by category</caption>
        <thead className="sr-only">
          <tr><th scope="col">Category</th><th scope="col">Share of total</th><th scope="col">Amount</th></tr>
        </thead>
        <tbody className="divide-y divide-slate-100">
          {items.map((c, i) => (
            <tr key={c.categoryId}>
              <td className="py-2">
                <span className="flex items-center gap-2">
                  <span className="h-2.5 w-2.5 shrink-0 rounded-full" style={{ background: palette[i % palette.length] }} aria-hidden="true" />
                  <span className="text-slate-700">{c.categoryName}</span>
                  {c.itemCount > 1 && <span className="text-xs text-slate-400">({c.itemCount} items)</span>}
                </span>
              </td>
              <td className="py-2 text-right text-xs text-slate-400">{((c.amount / total) * 100).toFixed(1)}%</td>
              <td className="tabular py-2 text-right font-medium text-slate-800">{formatINR(c.amount)}</td>
            </tr>
          ))}
        </tbody>
        <tfoot>
          <tr className="border-t-2 border-slate-200">
            <th scope="row" className="pt-2 text-left font-semibold text-slate-700">Total common expenses</th>
            <td />
            <td className="tabular pt-2 text-right font-semibold text-slate-900">{formatINR(total)}</td>
          </tr>
        </tfoot>
      </table>
    </div>
  );
}
