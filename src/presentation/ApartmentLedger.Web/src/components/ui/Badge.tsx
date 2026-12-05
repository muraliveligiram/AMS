import type { ReactNode } from 'react';
import { cn } from './cn';

type Tone = 'gray' | 'green' | 'red' | 'blue' | 'amber';
const tones: Record<Tone, string> = {
  gray: 'bg-slate-100 text-slate-700',
  green: 'bg-[#e8f1e9] text-[#4c7158]',
  red: 'bg-[#fff3f1] text-[#a24f44]',
  blue: 'bg-lavender-bg text-lavender-fg',
  amber: 'bg-peach-bg text-peach-fg',
};

export function Badge({ tone = 'gray', children }: { tone?: Tone; children: ReactNode }) {
  return (
    <span className={cn('inline-flex items-center rounded px-2 py-0.5 text-[11px] font-semibold', tones[tone])}>
      {children}
    </span>
  );
}
