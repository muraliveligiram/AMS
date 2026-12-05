import { useState } from 'react';
import { getErrorMessage } from '@/utils/errors';
import { Button } from './Button';
import { useToast } from './Toast';

interface Props {
  /** Name the browser saves the file as. */
  fileName: string;
  /** Fetches the PDF. */
  load: () => Promise<Blob>;
  label?: string;
  size?: 'sm' | 'md';
}

/** Fetches a PDF through the authenticated API client and saves it. */
export function DownloadPdfButton({ fileName, load, label = 'Download PDF', size = 'md' }: Props) {
  const toast = useToast();
  const [busy, setBusy] = useState(false);

  const download = async () => {
    setBusy(true);
    try {
      const file = await load();
      const url = URL.createObjectURL(new Blob([file], { type: 'application/pdf' }));
      const a = document.createElement('a');
      a.href = url;
      a.download = fileName;
      document.body.appendChild(a);
      a.click();
      a.remove();
      setTimeout(() => URL.revokeObjectURL(url), 1000);
    } catch (e) {
      toast.error(getErrorMessage(e, 'Could not download the PDF.'));
    } finally {
      setBusy(false);
    }
  };

  return (
    <Button variant="secondary" size={size} loading={busy} onClick={download}>
      {!busy && <span aria-hidden="true">⤓</span>}{label}
    </Button>
  );
}
