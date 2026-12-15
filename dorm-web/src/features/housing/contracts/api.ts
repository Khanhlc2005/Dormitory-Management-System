import { apiClient } from '../../../api/client';
import type { components } from '../../../api/schema';
import type { PagedResult, QueryParams } from '../../../api/types';

type Schemas = components['schemas'];

// Swagger đánh dấu mọi trường là optional; server luôn trả đủ, trừ hai trường chấm dứt.
export type Contract = Required<Schemas['ContractDto']> & {
  residentName: string;
  bedCode: string;
  roomNumber: string;
  buildingCode: string;
  displayStatus: string;
};

export type ContractQuery = QueryParams & { status?: string; residentId?: number; bedId?: number; roomId?: number };

export const contractApi = {
  list: async (params: ContractQuery) =>
    (await apiClient.get<PagedResult<Contract>>('/api/contracts', { params })).data,
  create: (body: Schemas['CreateContractRequest']) => apiClient.post('/api/contracts', body),
  terminate: (id: number, body: Schemas['TerminateContractRequest']) =>
    apiClient.post(`/api/contracts/${id}/terminate`, body),
};
