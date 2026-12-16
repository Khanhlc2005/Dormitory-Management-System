import { apiClient } from '../../api/client';
import type { PagedResult, QueryParams } from '../../api/types';

// ---- Repairs ----
export type RepairStatus =
  | 'Submitted'
  | 'Assigned'
  | 'InProgress'
  | 'Completed'
  | 'Rejected'
  | 'Cancelled';

export interface RepairListQuery extends QueryParams {
  buildingId?: number;
  status?: string;
  openOnly?: boolean;
}

export interface RepairListItemDto {
  id: number;
  requestNo: string;
  roomId: number;
  roomNumber: string;
  buildingId: number;
  buildingCode: string;
  residentId: number | null;
  residentName: string | null;
  title: string;
  status: RepairStatus;
  assignedStaffId: number | null;
  assignedStaffName: string | null;
  assignedStaffCode: string | null;
  createdAt: string;
  completedAt: string | null;
}

export interface RepairAssignmentDto {
  id: number;
  staffId: number;
  staffName: string;
  staffCode: string | null;
  assignedBy: number;
  assignedByName: string;
  assignedAt: string;
  isCurrent: boolean;
  note: string | null;
}

export interface RepairStatusHistoryDto {
  id: number;
  fromStatus: string | null;
  toStatus: string;
  changedBy: number;
  changedByName: string;
  changedAt: string;
  note: string | null;
}

export interface RepairDetailDto {
  id: number;
  requestNo: string;
  roomId: number;
  roomNumber: string;
  buildingId: number;
  buildingCode: string;
  residentId: number | null;
  residentName: string | null;
  title: string;
  description: string;
  status: RepairStatus;
  createdBy: number;
  createdByName: string;
  createdAt: string;
  updatedAt: string;
  completedAt: string | null;
  resolutionNote: string | null;
  currentAssignment: RepairAssignmentDto | null;
  statusHistory: RepairStatusHistoryDto[];
}

export interface CreateRepairRequest {
  roomId: number;
  title: string;
  description: string;
}

export interface AssignRepairRequest {
  staffId: number;
  note?: string;
}

export interface ChangeRepairStatusRequest {
  action: 'Start' | 'Complete' | 'Reject' | 'Cancel';
  note?: string;
  resolutionNote?: string;
}

export interface AssignableStaffDto {
  id: number;
  fullName: string;
  staffCode: string | null;
  email: string;
  openJobsCount: number;
}

export interface RepairRoomOptionDto {
  id: number;
  roomNumber: string;
  buildingId: number;
  buildingCode: string;
  buildingName: string;
}

// ---- Audit Logs ----
export interface AuditLogListQuery extends QueryParams {
  entityName?: string;
  userId?: number;
  from?: string;
  to?: string;
  entityId?: string;
}

export interface AuditLogDto {
  id: number;
  userId: number | null;
  userFullName: string | null;
  userEmail: string | null;
  action: string;
  entityName: string;
  entityId: string;
  oldValues: string | null;
  newValues: string | null;
  timestamp: string;
  ipAddress: string | null;
}

// ---- Dashboard ----
export interface DashboardQuery {
  from?: string;
  to?: string;
  buildingId?: number;
  utilityType?: string;
}

/** D-98: chỗ ở tính theo Capacity của phòng. */
export interface CapacitySummaryDto {
  totalCapacity: number;
  usableCapacity: number;
  occupiedCapacity: number;
  availableCapacity: number;
}

export interface RepairStatusSummaryDto {
  openRepairs: number;
  submitted: number;
  assigned: number;
  inProgress: number;
  completed: number;
  rejected: number;
  cancelled: number;
}

export interface DashboardSummaryDto {
  fromMonth: string;
  toMonth: string;
  referenceDate: string;
  occupancyRate: number | null;
  capacity: CapacitySummaryDto;
  revenue: number;
  totalBilled: number;
  outstandingCharges: number;
  overdueInvoiceCount: number;
  overdueAmount: number;
  electricityKwh: number;
  waterM3: number;
  repairs: RepairStatusSummaryDto;
}

export interface BuildingSummaryRowDto {
  buildingId: number | null;
  buildingCode: string;
  buildingName: string;
  totalRooms: number;
  totalCapacity: number;
  usableCapacity: number;
  occupiedCapacity: number;
  occupancyRate: number | null;
  electricityKwh: number;
  waterM3: number;
  billedAmount: number;
  revenue: number;
  outstandingAmount: number;
  openRepairs: number;
  completedRepairs: number;
}

export interface DashboardByBuildingDto {
  fromMonth: string;
  toMonth: string;
  items: BuildingSummaryRowDto[];
  total: BuildingSummaryRowDto;
}

export interface MonthlyReportPointDto {
  month: string;
  billedAmount: number;
  collectedAmount: number;
  electricityKwh: number;
  waterM3: number;
  newRepairs: number;
  completedRepairs: number;
}

export interface AbnormalUsageDto {
  roomId: number;
  roomNumber: string;
  buildingCode: string;
  month: string;
  utilityType: string;
  consumption: number;
  threeMonthAverage: number;
  deviationPercent: number | null;
  flag: string;
}

// ---- API Functions ----
export const serviceApi = {
  // Repairs
  listRepairs: async (params: RepairListQuery) =>
    (await apiClient.get<PagedResult<RepairListItemDto>>('/api/repairs', { params })).data,
  getRepair: async (id: number) =>
    (await apiClient.get<RepairDetailDto>(`/api/repairs/${id}`)).data,
  createRepair: async (payload: CreateRepairRequest) =>
    (await apiClient.post<RepairDetailDto>('/api/repairs', payload)).data,
  assignRepair: async (id: number, payload: AssignRepairRequest) =>
    (await apiClient.post<RepairDetailDto>(`/api/repairs/${id}/assign`, payload)).data,
  changeRepairStatus: async (id: number, payload: ChangeRepairStatusRequest) =>
    (await apiClient.patch<RepairDetailDto>(`/api/repairs/${id}/status`, payload)).data,
  listAssignableStaff: async () =>
    (await apiClient.get<AssignableStaffDto[]>('/api/repairs/assignable-staff')).data,
  listAvailableRooms: async () =>
    (await apiClient.get<RepairRoomOptionDto[]>('/api/repairs/available-rooms')).data,

  // Audit Logs
  listAuditLogs: async (params: AuditLogListQuery) =>
    (await apiClient.get<PagedResult<AuditLogDto>>('/api/audit-logs', { params })).data,

  // Dashboard
  getDashboardSummary: async (params: DashboardQuery) =>
    (await apiClient.get<DashboardSummaryDto>('/api/dashboard/summary', { params })).data,
  getDashboardByBuilding: async (params: DashboardQuery) =>
    (await apiClient.get<DashboardByBuildingDto>('/api/dashboard/by-building', { params })).data,
  getDashboardMonthly: async (params: DashboardQuery) =>
    (await apiClient.get<MonthlyReportPointDto[]>('/api/dashboard/monthly', { params })).data,
  getDashboardAbnormalUsage: async (params: DashboardQuery) =>
    (await apiClient.get<AbnormalUsageDto[]>('/api/dashboard/abnormal-usage', { params })).data,
};
