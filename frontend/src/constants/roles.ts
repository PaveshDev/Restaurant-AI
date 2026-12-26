export const UserRole = {
  SuperAdmin: 'SuperAdmin',
  RestaurantOwner: 'RestaurantOwner',
  RestaurantManager: 'RestaurantManager',
  RestaurantStaff: 'RestaurantStaff',
  Customer: 'Customer',
  Kitchen: 'Kitchen',
  Cashier: 'Cashier',
} as const;

export type UserRoleType = (typeof UserRole)[keyof typeof UserRole];
