import { Space } from 'antd';
import { useSearchParams } from 'react-router-dom';
import { useAuth } from '../../../auth/AuthContext';
import { ROLES } from '../../../auth/roles';
import { RoomContracts } from '../contracts/RoomContracts';
import { BuildingList } from './BuildingList';
import { RoomDetail } from './RoomDetail';
import { RoomList } from './RoomList';

const toId = (value: string | null) => (value && /^[1-9]\d{0,8}$/.test(value) ? Number(value) : undefined);

/**
 * Ba cấp Building → Room → chi tiết phòng (nội thất, hợp đồng). Cấp đang xem nằm trên URL (?buildingId= hoặc ?roomId=)
 * nên drill-down và nút Back của trình duyệt dùng được. Quyền ghi thật do server quyết định.
 */
export function BuildingsPage() {
  const { user } = useAuth();
  const [params, setParams] = useSearchParams();
  const canWrite = user?.role === ROLES.DormitoryAdmin;
  const buildingId = toId(params.get('buildingId'));
  const roomId = toId(params.get('roomId'));

  if (roomId) {
    // Staff không được đọc hợp đồng (ma trận phân quyền M1).
    const canReadContracts = user?.role !== ROLES.MaintenanceStaff;
    return (
      <Space key={roomId} orientation="vertical" size="large" style={{ width: '100%' }}>
        <RoomDetail roomId={roomId} canWrite={canWrite} />
        {canReadContracts && <RoomContracts roomId={roomId} />}
        {/* TODO(M2): chỉ số điện nước và hóa đơn của phòng (roomId) gắn vào đây. */}
      </Space>
    );
  }
  if (buildingId) {
    return (
      <RoomList
        key={buildingId}
        buildingId={buildingId}
        canWrite={canWrite}
        onOpen={(id) => setParams({ buildingId: String(buildingId), roomId: String(id) })}
      />
    );
  }
  return <BuildingList canWrite={canWrite} onOpen={(id) => setParams({ buildingId: String(id) })} />;
}
