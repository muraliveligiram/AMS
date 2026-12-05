import { Link, Route, Routes } from 'react-router-dom';
import { AdminLayout } from '@/components/layout/AdminLayout';
import { OwnerLayout } from '@/components/layout/OwnerLayout';
import { ApartmentsPage } from '@/features/apartments/ApartmentsPage';
import { LoginPage } from '@/features/auth/LoginPage';
import { CategoriesPage } from '@/features/categories/CategoriesPage';
import { AdminDashboardPage } from '@/features/dashboard/AdminDashboardPage';
import { MonthlyExpensesPage } from '@/features/expenses/MonthlyExpensesPage';
import { FlatExpensesPage } from '@/features/flatCharges/FlatExpensesPage';
import { FlatsPage } from '@/features/flats/FlatsPage';
import { LedgerPage } from '@/features/ledger/LedgerPage';
import { PaymentsPage } from '@/features/payments/PaymentsPage';
import { OwnerDashboardPage } from '@/features/ledger/OwnerDashboardPage';
import { UsersPage } from '@/features/users/UsersPage';
import { WaterPage } from '@/features/water/WaterPage';
import { HomeRedirect, RequireRole } from './RequireRole';

export function AppRoutes() {
  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />
      <Route path="/" element={<HomeRedirect />} />

      <Route path="/admin" element={<RequireRole role={['Admin', 'ApartmentAdmin']}><AdminLayout /></RequireRole>}>
        <Route index element={<HomeRedirect />} />
        <Route path="dashboard" element={<AdminDashboardPage />} />
        <Route path="users" element={<RequireRole role="Admin"><UsersPage /></RequireRole>} />
        <Route path="apartments" element={<ApartmentsPage />} />
        <Route path="flats" element={<FlatsPage />} />
        <Route path="categories" element={<RequireRole role="Admin"><CategoriesPage /></RequireRole>} />
        <Route path="expenses" element={<MonthlyExpensesPage />} />
        <Route path="flat-expenses" element={<FlatExpensesPage />} />
        <Route path="water" element={<WaterPage />} />
        <Route path="ledger" element={<LedgerPage />} />
        <Route path="payments" element={<PaymentsPage />} />
      </Route>

      <Route path="/owner" element={<RequireRole role="FlatOwner"><OwnerLayout /></RequireRole>}>
        <Route index element={<HomeRedirect />} />
        <Route path="dashboard" element={<OwnerDashboardPage />} />
      </Route>

      <Route path="*" element={<NotFound />} />
    </Routes>
  );
}

function NotFound() {
  return (
    <main className="flex min-h-screen flex-col items-center justify-center gap-3 px-4 text-center">
      <p className="text-5xl font-semibold text-slate-300">404</p>
      <h1 className="text-lg font-semibold">Page not found</h1>
      <Link to="/" className="text-sm font-medium text-brand-700 hover:underline">Go to your dashboard</Link>
    </main>
  );
}
