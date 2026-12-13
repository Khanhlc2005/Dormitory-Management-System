import { useSearchParams } from 'react-router-dom';
import { useAuth } from '../../../auth/AuthContext';
import { ROLES } from '../../../auth/roles';
import { BedList } from './BedList';
import { BuildingList } from './BuildingList';
import { RoomList } from './RoomList';

const toId = (value: string | null) => (value && /^[1-9]\d{0,8}$/.test(value) ? Number(value) : undefined);

/**
 * Ba cấp Building → Room → Bed. Cấp đang xem nằm trên URL (?buildingId= hoặc ?roomId=)
 * nên drill-down và nút Back của trình duyệt dùng được. Quyền ghi thật do server quyết định.
 */
export function BuildingsPage() {
  const { user } = useAuth();
  const [params, setParams] = useSearchParams();
  const canWrite = user?.role === ROLES.DormitoryAdmin;
  const buildingId = toId(params.get('buildingId'));
  const roomId = toId(params.get('roomId'));

  if (roomId) return <BedList key={roomId} roomId={roomId} canWrite={canWrite} />;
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
