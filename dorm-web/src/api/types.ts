export type UserRole =
  | 'DormitoryAdmin'
  | 'Resident'
  | 'MaintenanceStaff'
  | 'FinanceOfficer'
  | 'Manager';

export interface UserInfoDto {
  id: number;
  fullName: string;
  email: string;
  role: UserRole;
  residentId: number | null;
  residentStatus: string | null;
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface LoginResponse {
  token: string;
  expiresAt: string;
  user: UserInfoDto;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface QueryParams {
  search?: string;
  sort?: string;
  order?: 'asc' | 'desc';
  page?: number;
  pageSize?: number;
}

export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  ruleCode?: string;
  errors?: Record<string, string[]>;
}

export interface ApiError {
  status: number;
  title: string;
  message: string;
  ruleCode?: string;
  fieldErrors?: Record<string, string[]>;
}
