import { workspaces } from '@/routes/workspaces';
import { useQueryClient } from '@tanstack/react-query';
import { useRef, useState, type ReactNode } from 'react';
import { NavLink, useLocation } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { restaurantApi } from '@/api/restaurantApi';
import { useAuthStore } from '@/store/authStore';
import { ServiceAlerts } from '@/features/dining/Floor';
import { useBoard } from '@/features/dining/dining';
import './staff.css';

const icons = {
  overview: 'M3 3h7v7H3zM14 3h7v7h-7zM3 14h7v7H3zM14 14h7v7h-7z',
  floor: 'M3 7h18v4H3zM5 11v9m14-9v9M5 15h14',
  kitchen: 'M3 17a9 9 0 0 1 18 0H3Zm-1 3h20M12 8V5m-2 0h4',
  cashier: 'M5 8h14l2 8v4H3v-4L5 8ZM8 4h8v4H8zM4 16h16M8 12h1m3 0h1m3 0h1',
  history: 'M3 4v6h6M3 10a9 9 0 1 1 2 8M12 7v5l3 2',
  customers: 'M15 8a4 4 0 1 1-8 0 4 4 0 1 1 8 0ZM3 21a8 7 0 0 1 16 0M18 5q5 3 0 6m1 4q3 1 3 5',
  rewards: 'M3 9h18v4H3zM5 13v8h14v-8M12 9v12m0-12Q1 9 6 4q4-3 6 5 2-8 6-5 5 5-6 5',
  insights: 'M4 4v16h17M9 16v-5m5 5V5m5 11V9',
  feedback: 'M4 4h16v13H9l-5 4zM8 9h8m-8 4h4',
  messaging: 'M3 5h18v14H3zM3 6l9 7 9-7',
  menu: 'M5 3h14v18H5zM9 8h6m-6 4h6m-6 4h3',
  qr: 'M3 3h6v6H3zM15 3h6v6h-6zM3 15h6v6H3zM15 15h2v2h4m-6 4h2m4 0h.1',
  staff: 'M4 5h16v16H4zM9 3h6v4H9zM14 12a2 2 0 1 1-4 0 2 2 0 1 1 4 0ZM8 18q4-6 8 0',
  ai: 'M10 4Q9 11 2 12q7 1 8 9 1-8 8-9-7-1-8-8ZM19 2v6m-3-3h6',
  exit: 'M10 4H4v16h6m-1-8h12m-5-5 5 5-5 5',
  open: 'M3 6h18M3 12h18M3 18h18',
  close: 'M5 5l14 14M5 19 19 5',
};

function Icon({ name }: { name: keyof typeof icons }) {
  return <svg width="19" height="19" viewBox="0 0 24 24" fill="none" stroke="currentColor"
    strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    <path d={icons[name]} />
  </svg>;
}

type Item = [string, string, keyof typeof icons];

export function StaffLayout({ children }: { children: ReactNode }) {
  const { user, clearSession } = useAuthStore();
  const { data: board } = useBoard();
  const { data: restaurant } = useQuery({
    queryKey: ['current-restaurant', user?.tenantId],
    queryFn: restaurantApi.getCurrent,
    enabled: user?.role !== 'SuperAdmin',
  });
  const queries = useQueryClient();
  const admin = user?.role === 'SuperAdmin';
  const workspace = user && workspaces[user.role];
  const groups: [string, Item[]][] = admin ? [['Administration', [['/platform', 'Platform', 'overview']]]] : [
    ['Service', [
      ['/dashboard', 'Overview', 'overview'],
      ['/floor', 'Table service', 'floor'],
      ['/orders', 'Kitchen', 'kitchen'],
      ['/cashier', 'Cashier', 'cashier'],
      ['/orders/history', 'Order history', 'history'],
    ]],
    ['Guests', [
      ['/customers', 'Customers', 'customers'],
      ['/loyalty', 'Rewards', 'rewards'],
      ['/feedback', 'Feedback', 'feedback'],
      ['/messaging', 'Messaging', 'messaging'],
    ]],
    ['Restaurant', [
      ['/menu', 'Menu', 'menu'],
      ['/tables', 'Tables & QR', 'qr'],
      ['/staff', 'Staff', 'staff'],
      ['/insights', 'Analytics', 'insights'],
      ['/ai-settings', 'AI assistant', 'ai'],
    ]],
  ];
  const { pathname } = useLocation();
  const [open, setOpen] = useState(false);
  const toggle = useRef<HTMLButtonElement>(null);
  const navigation = groups.map(([title, items]) => ({
    title, items: items.filter(([path]) => workspace?.paths.includes(path)),
  })).filter((group) => group.items.length);
  const compact = !navigation.some((group) => group.items.length > 1) && navigation.length === 1;
  const name = restaurant?.name ?? board?.name ?? 'RestaurantAI';
  return (
    <div className={compact ? "staff-shell staff-compact" : "staff-shell"}>
      <header className="staff-rail print:hidden" onKeyDown={(e) => {
        if (open && e.key === 'Escape') {
          setOpen(false);
          toggle.current?.focus();
        }
      }}>
        <div className="staff-brand">
          <span aria-hidden="true">{name[0]}</span>
          <div><strong>{name}</strong><small>{workspace?.label}</small></div>
          {!compact && <button ref={toggle} aria-label="Navigation" aria-expanded={open} aria-controls="staff-links"
            onClick={() => setOpen(!open)}><Icon name={open ? 'close' : 'open'} /></button>}
        </div>
        <div id="staff-links" data-open={open}>
          {!compact && <nav aria-label="Staff navigation">
            {navigation.map(({ title, items }) => (
                <section key={title}>
                  <h2>{title}</h2>
                  {items.map(([to, label, icon]) => (
                    <NavLink end key={to} to={to} onClick={() => setOpen(false)}>
                      <Icon name={icon} />{label}
                    </NavLink>
                  ))}
                </section>
            ))}
          </nav>}
          <button className="staff-out" onClick={() => { clearSession(); queries.clear(); }}><Icon name="exit" />Sign out</button>
        </div>
      </header>
      <div className="staff-work">
        {user?.role !== 'Kitchen' && user?.role !== 'Cashier' && !admin && <ServiceAlerts />}
        <main className="staff-main" key={pathname}>{children}</main>
      </div>
    </div>
  );
}
