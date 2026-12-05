import { Badge } from '@/components/ui';
import type { PaymentStatus } from '@/types';

const map: Record<PaymentStatus, { tone: 'green' | 'red' | 'amber' | 'blue' | 'gray'; label: string }> = {
  Paid: { tone: 'green', label: 'Paid' },
  Overpaid: { tone: 'blue', label: 'Paid + extra' },
  Partial: { tone: 'amber', label: 'Partial' },
  Unpaid: { tone: 'red', label: 'Unpaid' },
  NoDues: { tone: 'gray', label: 'No dues' },
};

export function PaymentStatusBadge({ status }: { status: PaymentStatus }) {
  const { tone, label } = map[status];
  return <Badge tone={tone}>{label}</Badge>;
}
