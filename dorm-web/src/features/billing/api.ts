import { apiClient, parseApiError } from '../../api/client';
import type { PagedResult, QueryParams } from '../../api/types';

export type UtilityType = 'Electricity' | 'Water';
export type InvoiceStatus = 'Unpaid' | 'PartiallyPaid' | 'Paid' | 'Cancelled';

export interface Reading {
  id: number;
  roomId: number;
  roomNumber: string;
  buildingId: number;
  buildingCode: string;
  month: string;
  utilityType: UtilityType;
  previousReading: number;
  currentReading: number;
  consumption: number;
  tariffId: number;
  tariffCode: string;
  unitPrice: number;
  readerId: number;
  readerName: string;
  readingDate: string;
  source: string;
  isLocked: boolean;
}

export interface Tariff {
  id: number;
  code: string;
  utilityType: UtilityType;
  unitPrice: number;
  effectiveFrom: string;
  effectiveTo: string | null;
  isCurrent: boolean;
}

export interface ImportError {
  stage: string;
  line: number | null;
  position: number | null;
  path: string | null;
  message: string;
  ruleCode: string | null;
}

export interface Invoice {
  id: number;
  invoiceNo: string;
  contractId: number;
  residentId: number;
  residentName: string;
  roomId: number;
  buildingCode: string;
  roomNumber: string;
  month: string;
  issueDate: string;
  dueDate: string;
  totalAmount: number;
  paidAmount: number;
  balance: number;
  status: InvoiceStatus;
  isOverdue: boolean;
  cancelReason: string | null;
}

export interface InvoiceLine {
  id: number;
  lineType: 'Rent' | 'Electricity' | 'Water';
  description: string;
  quantity: number;
  unitPrice: number;
  amount: number;
  readingId: number | null;
}

export interface Payment {
  id: number;
  invoiceId: number;
  invoiceNo: string;
  amount: number;
  paidAt: string;
  method: 'Cash' | 'BankTransfer';
  referenceNo: string | null;
  recordedBy: number;
  recordedByName: string;
}

export interface InvoiceDetail {
  invoice: Invoice;
  lines: InvoiceLine[];
  payments: Payment[];
}

export interface GenerateResult {
  month: string;
  created: { id: number; invoiceNo: string; contractId: number; residentId: number; roomId: number; totalAmount: number }[];
  skipped: number;
  missing: { roomId: number; buildingCode: string; roomNumber: string; missingTypes: string[] }[];
  vacant: { roomId: number; buildingCode: string; roomNumber: string; electricityConsumption: number; waterConsumption: number }[];
}

export interface RoomOption {
  id: number;
  buildingId: number;
  buildingCode: string;
  roomNumber: string;
}

export interface BuildingOption {
  id: number;
  code: string;
  name: string;
}

export type ReadingQuery = QueryParams & { month?: string; utilityType?: UtilityType; buildingId?: number };
export type InvoiceQuery = QueryParams & { month?: string; status?: InvoiceStatus; buildingId?: number; overdue?: boolean };

const get = async <T>(url: string, params?: object) => (await apiClient.get<T>(url, { params })).data;

export const billingApi = {
  readings: (q: ReadingQuery) => get<PagedResult<Reading>>('/api/readings', q),
  createReading: (body: {
    roomId: number; month: string; utilityType: UtilityType; previousReading?: number | null;
    currentReading: number; readingDate: string;
  }) => apiClient.post<Reading>('/api/readings', body),
  updateReading: (id: number, body: { currentReading: number; readingDate: string }) =>
    apiClient.put<Reading>(`/api/readings/${id}`, body),
  importXml: async (file: File) => {
    const form = new FormData();
    form.append('file', file);
    // Bỏ Content-Type mặc định (application/json) để trình duyệt tự đặt multipart kèm boundary
    return (await apiClient.post<{ imported: number }>('/api/readings/import', form, {
      headers: { 'Content-Type': undefined },
    })).data;
  },
  exportXml: async (month: string, buildingId?: number) =>
    (await apiClient.get<Blob>('/api/readings/export', { params: { month, buildingId }, responseType: 'blob' })).data,

  tariffs: (q: QueryParams & { utilityType?: UtilityType }) => get<PagedResult<Tariff>>('/api/tariffs', q),
  createTariff: (body: { code: string; utilityType: UtilityType; unitPrice: number; effectiveFrom: string }) =>
    apiClient.post<Tariff>('/api/tariffs', body),

  invoices: (q: InvoiceQuery) => get<PagedResult<Invoice>>('/api/invoices', q),
  invoice: (id: number) => get<InvoiceDetail>(`/api/invoices/${id}`),
  generate: async (month: string) => (await apiClient.post<GenerateResult>('/api/invoices/generate', { month })).data,
  cancel: async (id: number, reason: string) =>
    (await apiClient.post<InvoiceDetail>(`/api/invoices/${id}/cancel`, { reason })).data,
  pay: async (id: number, body: { amount: number; method: 'Cash' | 'BankTransfer'; referenceNo?: string; paidAt?: string }) =>
    (await apiClient.post<InvoiceDetail>(`/api/invoices/${id}/payments`, body)).data,

  rooms: (search?: string) =>
    get<PagedResult<RoomOption>>('/api/rooms', { search: search || undefined, pageSize: 100, sort: 'roomNumber' }),
  buildings: () => get<PagedResult<BuildingOption>>('/api/buildings', { pageSize: 100 }),
};

/** Câu báo lỗi của server, kèm mã business rule (không lặp nếu server đã ghi sẵn mã). */
export function errorText(error: unknown): string {
  const { message, title, ruleCode } = parseApiError(error);
  // Import XML trả errors[] là mảng object, parseApiError có thể lấy nhầm object làm message -> luôn ép về chuỗi
  const text = typeof message === 'string' ? message : title;
  return ruleCode && !text.includes(ruleCode) ? `${ruleCode}: ${text}` : text;
}

/**
 * Lỗi import XML: server trả ProblemDetails với extension errors[] (D-67). Interceptor của apiClient đã đổi lỗi
 * axios thành ApiError, nên mảng nằm ở fieldErrors (không còn response.data).
 */
export function importErrors(error: unknown): ImportError[] {
  const fromApi = parseApiError(error).fieldErrors as unknown;
  if (Array.isArray(fromApi)) return fromApi as ImportError[];
  const data = (error as { response?: { data?: { errors?: unknown } } })?.response?.data;
  return Array.isArray(data?.errors) ? (data.errors as ImportError[]) : [];
}

/** Ngày hôm nay theo giờ Việt Nam, dạng yyyy-MM-dd. */
export function todayVn(): string {
  return new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Ho_Chi_Minh', year: 'numeric', month: '2-digit', day: '2-digit' }).format(new Date());
}

/** Tháng trước theo giờ Việt Nam, dạng yyyy-MM. */
export function previousMonth(): string {
  const [y, m] = new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Ho_Chi_Minh', year: 'numeric', month: '2-digit' })
    .format(new Date()).split('-').map(Number);
  const d = new Date(Date.UTC(y, m - 2, 1));
  return `${d.getUTCFullYear()}-${String(d.getUTCMonth() + 1).padStart(2, '0')}`;
}

export const MONTH_PATTERN = /^\d{4}-(0[1-9]|1[0-2])$/;
