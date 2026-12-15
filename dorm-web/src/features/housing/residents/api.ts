import { apiClient } from '../../../api/client';
import type { components } from '../../../api/schema';
import type { PagedResult, QueryParams } from '../../../api/types';

type Schemas = components['schemas'];

// Swagger đánh dấu mọi trường là optional; server luôn trả đủ, trừ các trường duyệt hồ sơ.
export type Resident = Required<Schemas['ResidentDto']> & {
  studentCode: string;
  fullName: string;
  phone: string;
  email: string;
  status: string;
};

export type ResidentQuery = QueryParams & { status?: string };

export const residentApi = {
  list: async (params: ResidentQuery) =>
    (await apiClient.get<PagedResult<Resident>>('/api/residents', { params })).data,
  get: async (id: number) => (await apiClient.get<Resident>(`/api/residents/${id}`)).data,
  update: (id: number, body: Schemas['UpdateResidentRequest']) => apiClient.put(`/api/residents/${id}`, body),
  approve: (id: number) => apiClient.post(`/api/residents/${id}/approve`, {}),
  reject: (id: number, reviewNote: string) => apiClient.post(`/api/residents/${id}/reject`, { reviewNote }),
};
