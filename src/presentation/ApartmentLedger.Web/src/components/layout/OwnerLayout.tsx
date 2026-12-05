import { Outlet } from 'react-router-dom';
import { Brand, Footer, todayLabel } from './Brand';
import { UserMenu } from './UserMenu';

export function OwnerLayout() {
  return (
    <div className="min-h-screen">
      <header className="sticky top-0 z-20 border-b border-[#e8ede8] bg-white/90 backdrop-blur">
        <div className="mx-auto flex h-[60px] max-w-4xl items-center justify-between gap-4 px-4">
          <Brand to="/owner/dashboard" />
          <div className="flex items-center gap-5">
            <span className="hidden text-xs text-[#89958e] md:inline">{todayLabel()}</span>
            <UserMenu showName />
          </div>
        </div>
      </header>
      <div className="mx-auto max-w-4xl px-4">
        <main id="main">
          <Outlet />
        </main>
        <Footer />
      </div>
    </div>
  );
}
