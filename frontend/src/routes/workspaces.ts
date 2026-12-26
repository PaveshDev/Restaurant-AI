import type { UserRoleType } from '@/constants/roles';

const management = [
  '/dashboard', '/floor', '/orders', '/orders/history', '/cashier', '/loyalty',
  '/feedback', '/messaging', '/insights', '/menu', '/tables', '/customers', '/ai-settings',
];

export const workspaces: Record<UserRoleType, { label: string; paths: string[] }> = {
  RestaurantOwner: { label: 'Administrator', paths: [...management, '/staff'] },
  RestaurantManager: { label: 'Manager', paths: management },
  RestaurantStaff: { label: 'Waiter', paths: ['/floor'] },
  Kitchen: { label: 'Kitchen staff', paths: ['/orders'] },
  Cashier: { label: 'Cashier', paths: ['/cashier', '/loyalty', '/orders/history'] },
  SuperAdmin: { label: 'Platform administrator', paths: ['/platform'] },
  Customer: { label: 'Customer', paths: [] },
};

export function homeFor(role?: UserRoleType) {
  return role ? workspaces[role]?.paths[0] ?? '/login' : '/login';
}
