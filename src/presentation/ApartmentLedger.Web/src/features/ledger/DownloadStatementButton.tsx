import { DownloadPdfButton } from '@/components/ui';
import type { Period } from '@/types';

interface Props {
  flatNumber: string;
  period: Period;
  /** Fetches the PDF (admin or owner endpoint). */
  load: () => Promise<Blob>;
  size?: 'sm' | 'md';
}

/** Downloads a flat's monthly statement as a PDF, e.g. Statement-Flat-101-2026-10.pdf. */
export function DownloadStatementButton({ flatNumber, period, load, size }: Props) {
  const fileName = `Statement-Flat-${flatNumber.replace(/[^a-z0-9]/gi, '-')}-${period.year}-${String(period.month).padStart(2, '0')}.pdf`;
  return <DownloadPdfButton fileName={fileName} load={load} size={size} />;
}
