import { useMutation, useQueryClient } from '@tanstack/react-query';
import { apiClient, parseApiError } from '../../../api/client';
import type { components } from '../../../api/schema';
import type { PagedResult, QueryParams } from '../../../api/types';

type Schemas = components['schemas'];

// Swagger đánh dấu mọi trường của DTO là optional; server luôn trả đủ.
export type Building = Required<Schemas['BuildingDto']> & { code: string; name: string };
export type Room = Required<Schemas['RoomDto']> & { roomNumber: string; buildingCode: string };
export type Bed = Required<Schemas['BedDto']> & { bedCode: string; status: string };
export type RoomDetail = Omit<Required<Schemas['RoomDetailDto']>, 'beds'> & {
  roomNumber: string;
  buildingCode: string;
  beds: Bed[];
};

export type BuildingQuery = QueryParams & { isActive?: boolean };
export type RoomQuery = BuildingQuery & { buildingId: number };

const get = async <T>(url: string, params?: object) => (await apiClient.get<T>(url, { params })).data;

export const housingApi = {
  buildings: (query: BuildingQuery) => get<PagedResult<Building>>('/api/buildings', query),
  building: (id: number) => get<Building>(`/api/buildings/${id}`),
  createBuilding: (body: Schemas['CreateBuildingRequest']) => apiClient.post('/api/buildings', body),
  updateBuilding: (id: number, body: Schemas['UpdateBuildingRequest']) => apiClient.put(`/api/buildings/${id}`, body),
  deleteBuilding: (id: number) => apiClient.delete(`/api/buildings/${id}`),

  rooms: (query: RoomQuery) => get<PagedResult<Room>>('/api/rooms', query),
  room: (id: number) => get<RoomDetail>(`/api/rooms/${id}`),
  createRoom: (body: Schemas['CreateRoomRequest']) => apiClient.post('/api/rooms', body),
  updateRoom: (id: number, body: Schemas['UpdateRoomRequest']) => apiClient.put(`/api/rooms/${id}`, body),
  deleteRoom: (id: number) => apiClient.delete(`/api/rooms/${id}`),

  beds: (roomId: number, from: string, to: string) => get<Bed[]>(`/api/rooms/${roomId}/beds`, { from, to }),
  createBed: (roomId: number, body: Schemas['CreateBedRequest']) => apiClient.post(`/api/rooms/${roomId}/beds`, body),
  updateBed: (id: number, body: Schemas['UpdateBedRequest']) => apiClient.put(`/api/beds/${id}`, body),
  deleteBed: (id: number) => apiClient.delete(`/api/beds/${id}`),
};

/** Câu báo lỗi của server, kèm mã business rule (không lặp nếu server đã ghi sẵn mã). */
export function errorText(error: unknown): string {
  const { message, ruleCode } = parseApiError(error);
  return ruleCode && !message.startsWith(ruleCode) ? `${ruleCode}: ${message}` : message;
}

/** Sau mỗi thay đổi, tải lại toàn bộ dữ liệu Housing (số phòng/giường ở cấp trên cũng đổi). */
export function useHousingMutation<TVariables>(mutationFn: (variables: TVariables) => Promise<unknown>) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn,
    onSettled: () => queryClient.invalidateQueries({ queryKey: ['housing'] }),
  });
}
