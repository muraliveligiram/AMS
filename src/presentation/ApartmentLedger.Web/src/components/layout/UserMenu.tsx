import { useEffect, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { ChangePasswordModal } from '@/features/auth/ChangePasswordModal';
import { roleLabel, useAuth } from '@/hooks/useAuth';
import { Avatar } from './Brand';

export function UserMenu({ showName = false }: { showName?: boolean }) {
  const { user, logout } = useAuth();
  const navigate = useNavigate();
  const [open, setOpen] = useState(false);
  const [changingPassword, setChangingPassword] = useState(false);
  const ref = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (!open) return;
    const onClick = (e: MouseEvent) => !ref.current?.contains(e.target as Node) && setOpen(false);
    const onKey = (e: KeyboardEvent) => e.key === 'Escape' && setOpen(false);
    document.addEventListener('mousedown', onClick);
    document.addEventListener('keydown', onKey);
    return () => {
      document.removeEventListener('mousedown', onClick);
      document.removeEventListener('keydown', onKey);
    };
  }, [open]);

  if (!user) return null;

  return (
    <div className="relative" ref={ref}>
      <button
        type="button"
        onClick={() => setOpen((o) => !o)}
        aria-haspopup="menu"
        aria-expanded={open}
        aria-label={`Account menu for ${user.fullName}`}
        className="flex items-center gap-2 rounded-md p-1 hover:bg-brand-100"
      >
        <Avatar name={user.fullName} small />
        {showName && (
          <span className="hidden text-left sm:block">
            <span className="block text-xs font-semibold text-slate-800">{user.fullName}</span>
            <span className="block text-[11px] text-slate-400">{roleLabel(user.role)}</span>
          </span>
        )}
      </button>
      {open && (
        <div role="menu" className="absolute right-0 z-40 mt-2 w-56 overflow-hidden rounded-lg border border-slate-200 bg-white py-1 shadow-modal">
          <p className="truncate border-b border-slate-100 px-4 py-2 text-xs text-slate-500">{user.email}</p>
          <button role="menuitem" type="button" className="block w-full px-4 py-2 text-left text-sm text-slate-700 hover:bg-brand-50"
            onClick={() => { setOpen(false); setChangingPassword(true); }}>
            Change password
          </button>
          <button role="menuitem" type="button" className="block w-full px-4 py-2 text-left text-sm text-[#a24f44] hover:bg-[#fff3f1]"
            onClick={async () => { setOpen(false); await logout(); navigate('/login', { replace: true }); }}>
            Sign out
          </button>
        </div>
      )}
      <ChangePasswordModal open={changingPassword} onClose={() => setChangingPassword(false)} />
    </div>
  );
}
