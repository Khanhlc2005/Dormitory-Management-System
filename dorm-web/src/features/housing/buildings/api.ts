import { useMutation, useQueryClient } from '@tanstack/react-query';
import { apiClient, parseApiError } from '../../../api/client';
import type { components } from '../../../api/schema';
import type { PagedResult, QueryParams } from '../../../api/types';

type Schemas = components['schemas'];

// Swagger đánh dấu mọi trường của DTO là optional; server luôn trả đủ.
export type Building = Required<Schemas['BuildingDto']> & { code: string; name: string };
export type Room = Required<Schemas['RoomDto']> & { roomNumber: string; buildingCode: string };
export type Furniture = Required<Schemas['FurnitureDto']> & { name: string; status: string };

/** D-102: Active là mặc định của server; All bỏ lọc. */
export type ActivityStatus = 'Active' | 'Inactive' | 'All';
export type BuildingQuery = QueryParams & { status?: ActivityStatus };
/** from/to đi cùng nhau: mỗi phòng có thêm isAvailable; available=true chỉ giữ phòng còn chỗ (D-99). */
export type RoomQuery = BuildingQuery & { buildingId: number; from?: string; to?: string; available?: boolean };

const get = async <T>(url: string, params?: object) => (await apiClient.get<T>(url, { params })).data;

export const housingApi = {
  buildings: (query: BuildingQuery) => get<PagedResult<Building>>('/api/buildings', query),
  building: (id: number) => get<Building>(`/api/buildings/${id}`),
  createBuilding: (body: Schemas['CreateBuildingRequest']) => apiClient.post('/api/buildings', body),
  updateBuilding: (id: number, body: Schemas['UpdateBuildingRequest']) => apiClient.put(`/api/buildings/${id}`, body),
  deleteBuilding: (id: number) => apiClient.delete(`/api/buildings/${id}`),

  rooms: (query: RoomQuery) => get<PagedResult<Room>>('/api/rooms', query),
  room: (id: number) => get<Room>(`/api/rooms/${id}`),
  createRoom: (body: Schemas['CreateRoomRequest']) => apiClient.post('/api/rooms', body),
  updateRoom: (id: number, body: Schemas['UpdateRoomRequest']) => apiClient.put(`/api/rooms/${id}`, body),
  deleteRoom: (id: number) => apiClient.delete(`/api/rooms/${id}`),

  furniture: (roomId: number) => get<Furniture[]>(`/api/rooms/${roomId}/furniture`),
  addFurniture: (roomId: number, body: Schemas['AddFurnitureRequest']) => apiClient.post(`/api/rooms/${roomId}/furniture`, body),
  moveFurniture: (id: number, status: string, quantity: number) =>
    apiClient.post(`/api/furniture/${id}/status`, { status, quantity } satisfies Schemas['ChangeFurnitureStatusRequest']),
  deleteFurniture: (id: number) => apiClient.delete(`/api/furniture/${id}`),
};

/** Câu báo lỗi của server, kèm mã business rule (không lặp nếu server đã ghi sẵn mã). */
export function errorText(error: unknown): string {
  const { message, ruleCode } = parseApiError(error);
  return ruleCode && !message.startsWith(ruleCode) ? `${ruleCode}: ${message}` : message;
}

/** Sau mỗi thay đổi, tải lại toàn bộ dữ liệu Housing (số phòng/sức chứa ở cấp trên cũng đổi). */
export function useHousingMutation<TVariables>(mutationFn: (variables: TVariables) => Promise<unknown>) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn,
    onSettled: () => queryClient.invalidateQueries({ queryKey: ['housing'] }),
  });
}
