import type { UserRole } from '../api/types';

export const ROLES = {
  DormitoryAdmin: 'DormitoryAdmin' as UserRole,
  Resident: 'Resident' as UserRole,
  MaintenanceStaff: 'MaintenanceStaff' as UserRole,
  FinanceOfficer: 'FinanceOfficer' as UserRole,
  Manager: 'Manager' as UserRole,
};

export const ROLE_LABELS: Record<UserRole, string> = {
  DormitoryAdmin: 'Dormitory Administrator',
  Resident: 'Resident',
  MaintenanceStaff: 'Maintenance Staff',
  FinanceOfficer: 'Finance Officer',
  Manager: 'Manager',
};

export const ROLE_HOME_ROUTE: Record<UserRole, string> = {
  DormitoryAdmin: '/dashboard',
  Manager: '/dashboard',
  FinanceOfficer: '/invoices',
  MaintenanceStaff: '/repairs',
  Resident: '/my-dorm',
};

export const DASHBOARD_ROLES: UserRole[] = [
  ROLES.DormitoryAdmin,
  ROLES.Manager,
  ROLES.FinanceOfficer,
  ROLES.MaintenanceStaff,
];

export const REPAIR_ROLES: UserRole[] = [
  ROLES.DormitoryAdmin,
  ROLES.Manager,
  ROLES.MaintenanceStaff,
  ROLES.Resident,
];

export const AUDIT_ROLES: UserRole[] = [
  ROLES.DormitoryAdmin,
  ROLES.Manager,
];
