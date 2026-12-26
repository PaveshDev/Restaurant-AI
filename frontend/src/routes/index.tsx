import { Floor } from '@/features/dining/Floor';
import { Loyalty } from '@/features/loyalty/Loyalty';
import { Guest, Access, Privacy } from '@/features/loyalty/Guest';
import { Staff, Insights, Platform } from '@/features/loyalty/Management';
import { Checkout } from '@/features/orders/Cart';
import { Tracking } from '@/features/orders/Tracking';
import { Kitchen, FeedbackPage } from '@/features/orders/Kitchen';
import { Link, Route, Routes } from 'react-router-dom';
import { AiChatMenuPage } from '@/features/ai-assistant/AiChatMenuPage';
import { MessagingPage } from '@/features/messaging/MessagingPage';
import { AiSettingsPage } from '@/features/ai-assistant/AiSettingsPage';
import { LoginPage } from '@/features/authentication/LoginPage';
import { RegisterRestaurantPage } from '@/features/authentication/RegisterRestaurantPage';
import { CustomersPage } from '@/features/customers/CustomersPage';
import { MenuManagementPage } from '@/features/menu/MenuManagementPage';
import { RestaurantDashboardPage } from '@/features/restaurants/RestaurantDashboardPage';
import { PublicMenuPage } from '@/features/scan/PublicMenuPage';
import { ScanPage } from '@/features/scan/ScanPage';
import { TablesPage } from '@/features/tables/TablesPage';
import { ProtectedRoute } from '@/routes/ProtectedRoute';

/**
 * Root application router.
 */
export function AppRouter() {
  return (
    <Routes>
      <Route
        path="/"
        element={
          <main className="min-h-screen flex items-center justify-center bg-slate-50 text-slate-900 px-4">
            <div className="text-center space-y-4 p-6 max-w-lg">
              <h1 className="text-3xl font-semibold tracking-tight">RestaurantAI</h1>
              <p className="text-sm text-slate-600">
                AI-Powered Restaurant Customer Retention &amp; Loyalty Automation Platform
              </p>
              <div className="flex items-center justify-center gap-3 pt-2">
                <Link
                  to="/register"
                  className="rounded-lg bg-slate-900 px-4 py-2 text-sm font-medium text-white hover:bg-slate-800"
                >
                  Onboard Restaurant
                </Link>
                <Link
                  to="/login"
                  className="rounded-lg border border-slate-300 bg-white px-4 py-2 text-sm font-medium text-slate-700 hover:bg-slate-100"
                >
                  Sign In
                </Link>
              </div>
            </div>
          </main>
        }
      />
      <Route path="/scan/:qrToken/cart" element={<Checkout />} />
      <Route path="/order/:trackingToken" element={<Tracking />} />
      <Route path="/login" element={<LoginPage />} />
      <Route path="/register" element={<RegisterRestaurantPage />} />
      <Route path="/scan/:qrToken" element={<PublicMenuPage />} />
      <Route path="/scan/:qrToken/join" element={<ScanPage />} />
      <Route path="/scan/:qrToken/chat" element={<AiChatMenuPage />} />
      <Route path="/scan/:qrToken/menu" element={<PublicMenuPage />} />
      <Route path="/wallet/:token" element={<Guest wallet />} />
      <Route path="/refer/:token" element={<Guest />} />
      <Route path="/access/:token" element={<Access />} />
      <Route path="/reset" element={<Access />} />
      <Route path="/privacy" element={<Privacy />} />
      <Route element={<ProtectedRoute />}>
        <Route path="/floor" element={<Floor />} />
        <Route path="/cashier" element={<Floor cashier />} />
        <Route path="/loyalty" element={<Loyalty />} />
        <Route path="/staff" element={<Staff />} />
        <Route path="/insights" element={<Insights />} />
        <Route path="/platform" element={<Platform />} />
        <Route path="/orders" element={<Kitchen />} />
        <Route path="/orders/history" element={<Kitchen key="history" history />} />
        <Route path="/feedback" element={<FeedbackPage />} />
        <Route path="/dashboard" element={<RestaurantDashboardPage />} />
        <Route path="/tables" element={<TablesPage />} />
        <Route path="/menu" element={<MenuManagementPage />} />
        <Route path="/customers" element={<CustomersPage />} />
        <Route path="/messaging" element={<MessagingPage />} />
        <Route path="/ai-settings" element={<AiSettingsPage />} />
      </Route>
    </Routes>
  );
}
