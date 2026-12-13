import { useState } from 'react';
import { PlusOutlined } from '@ant-design/icons';
import { useQuery } from '@tanstack/react-query';
import { Button, Space, Tag, Tooltip } from 'antd';
import { Link } from 'react-router-dom';
import { ListPage, MoneyText, StatusTag } from '../../../components/common';
import { housingApi, useHousingMutation, type Room } from './api';
import { EntityFormModal } from './EntityFormModal';
import { ListFilters, RowActions } from './listControls';
import { useClampPage, useConfirmDelete, useListState } from './listHooks';
import { roomSchema, type RoomValues } from './schemas';

interface RoomListProps {
  buildingId: number;
  canWrite: boolean;
  onOpen: (id: number) => void;
}

export function RoomList({ buildingId, canWrite, onOpen }: RoomListProps) {
  const list = useListState('roomNumber:asc');
  const params = { ...list.query, buildingId, isActive: list.status ? list.status === 'Active' : undefined };
  const building = useQuery({
    queryKey: ['housing', 'building', buildingId],
    queryFn: () => housingApi.building(buildingId),
  });
  const rooms = useQuery({
    queryKey: ['housing', 'rooms', params],
    queryFn: () => housingApi.rooms(params),
  });
  useClampPage(list, rooms.data);
  const remove = useConfirmDelete();
  const [editing, setEditing] = useState<Room | 'new'>();
  const current = editing === 'new' ? undefined : editing;
  const code = building.data?.code ?? '…';
  const buildingInactive = building.data?.isActive === false;

  const save = useHousingMutation(({ isActive, ...values }: RoomValues) =>
    current
      ? housingApi.updateRoom(current.id, { ...values, isActive })
      : housingApi.createRoom({ ...values, buildingId }),
  );

  return (
    <>
      <ListPage<Room>
        header={{
          eyebrow: 'HOUSING',
          title: `Rooms in building ${code}`,
          subtitle: building.data?.name ?? undefined,
          breadcrumbItems: [{ title: <Link to="/buildings">Buildings</Link> }, { title: code }],
          actions: canWrite && (
            <Tooltip title={buildingInactive ? 'BR-05: Rooms cannot be added to an Inactive building.' : undefined}>
              <Button type="primary" icon={<PlusOutlined />} disabled={!building.data || buildingInactive} onClick={() => setEditing('new')}>
                New room
              </Button>
            </Tooltip>
          ),
        }}
        filters={
          <>
            {remove.alert}
            <ListFilters
              list={list}
              searchPlaceholder="Room number"
              statuses={['Active', 'Inactive']}
              sorts={[
                { value: 'roomNumber:asc', label: 'Room A → Z' },
                { value: 'roomNumber:desc', label: 'Room Z → A' },
                { value: 'floor:asc', label: 'Floor low → high' },
                { value: 'capacity:desc', label: 'Capacity high → low' },
                { value: 'monthlyRentPerBed:asc', label: 'Rent low → high' },
              ]}
            />
          </>
        }
        rowKey="id"
        data={rooms.data}
        isLoading={rooms.isLoading || building.isLoading}
        isError={rooms.isError || building.isError}
        error={building.error ?? rooms.error}
        onRetry={() => {
          void building.refetch();
          void rooms.refetch();
        }}
        page={list.page}
        pageSize={list.pageSize}
        onPageChange={list.setPage}
        onRowClick={(room) => onOpen(room.id)}
        emptyTitle="No rooms found"
        columns={[
          {
            title: 'Room',
            dataIndex: 'roomNumber',
            render: (number: string, room) => (
              <Button type="link" style={{ padding: 0 }} aria-label={`Open room ${number}`} onClick={(e) => { e.stopPropagation(); onOpen(room.id); }}>
                {number}
              </Button>
            ),
          },
          { title: 'Floor', dataIndex: 'floor', align: 'right' },
          {
            title: 'Beds / Capacity',
            render: (_, room) => (
              <Space>
                <span className="tabular-nums">{`${room.bedCount} / ${room.capacity}`}</span>
                {room.bedCount >= room.capacity && <Tag color="warning">Full</Tag>}
              </Space>
            ),
          },
          { title: 'Rent per bed', align: 'right', render: (_, room) => <MoneyText amount={room.monthlyRentPerBed} /> },
          { title: 'Status', render: (_, room) => <StatusTag status={room.isActive ? 'Active' : 'Inactive'} /> },
          ...(canWrite
            ? [
                {
                  title: 'Actions',
                  render: (_: unknown, room: Room) => (
                    <RowActions
                      name={`room ${room.roomNumber}`}
                      onEdit={() => setEditing(room)}
                      deleteDisabledReason={!room.isActive && room.bedCount > 0 ? 'The room is already Inactive.' : undefined}
                      onDelete={() =>
                        remove.ask({
                          title: `Delete room ${room.roomNumber}?`,
                          description:
                            room.bedCount === 0
                              ? 'The room has no beds, so it will be permanently deleted (or set to Inactive if other data refers to it).'
                              : 'The room has beds, so it will be set to Inactive. This is not allowed while there are active contracts (BR-05).',
                          run: () => housingApi.deleteRoom(room.id),
                        })
                      }
                    />
                  ),
                },
              ]
            : []),
        ]}
      />
      {remove.modal}
      {editing && (
        <EntityFormModal<RoomValues>
          title={current ? `Edit room ${current.roomNumber}` : `New room in building ${code}`}
          schema={roomSchema(current?.bedCount ?? 0)}
          initialValues={{
            roomNumber: current?.roomNumber ?? '',
            floor: current?.floor ?? 1,
            capacity: current?.capacity ?? 4,
            monthlyRentPerBed: current?.monthlyRentPerBed,
            isActive: current?.isActive ?? true,
          }}
          fields={[
            { name: 'roomNumber', label: 'Room number' },
            { name: 'floor', label: 'Floor', kind: 'number' },
            {
              name: 'capacity',
              label: 'Capacity (beds)',
              kind: 'number',
              hint: current ? `Beds currently in this room: ${current.bedCount} (BR-02).` : undefined,
            },
            { name: 'monthlyRentPerBed', label: 'Monthly rent per bed (VND)', kind: 'number' },
            ...(current ? [{ name: 'isActive' as const, label: 'Active', kind: 'switch' as const }] : []),
          ]}
          onSubmit={save.mutateAsync}
          onClose={() => setEditing(undefined)}
        />
      )}
    </>
  );
}
