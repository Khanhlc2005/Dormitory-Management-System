import { useState } from 'react';
import { PlusOutlined } from '@ant-design/icons';
import { useQuery } from '@tanstack/react-query';
import { Button, Space, Tag, Tooltip } from 'antd';
import { Link } from 'react-router-dom';
import { ListPage, MoneyText, StatusTag } from '../../../components/common';
import { housingApi, useHousingMutation, type ActivityStatus, type Room } from './api';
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
  const list = useListState('roomNumber:asc', 'Active');
  const params = { ...list.query, buildingId, status: list.status as ActivityStatus };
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
              statuses={['Active', 'Inactive', 'All']}
              allowClear={false}
              sorts={[
                { value: 'roomNumber:asc', label: 'Room A → Z' },
                { value: 'roomNumber:desc', label: 'Room Z → A' },
                { value: 'floor:asc', label: 'Floor low → high' },
                { value: 'capacity:desc', label: 'Capacity high → low' },
                { value: 'monthlyRentPerPerson:asc', label: 'Rent low → high' },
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
        emptyTitle={list.status === 'Active' && !list.search ? 'No active rooms' : 'No rooms found'}
        emptyDescription={
          list.status === 'Active'
            ? 'Only Active rooms are shown. Change the status filter to Inactive or All to see the others.'
            : undefined
        }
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
            title: 'Places taken / Capacity',
            render: (_, room) => (
              <Space>
                <span className="tabular-nums">{`${room.currentOccupants} / ${room.capacity}`}</span>
                {room.isOccupied && <Tag color="warning">Full</Tag>}
              </Space>
            ),
          },
          { title: 'Rent per person', align: 'right', render: (_, room) => <MoneyText amount={room.monthlyRentPerPerson} /> },
          { title: 'Status', render: (_, room) => <StatusTag status={room.isActive ? 'Active' : 'Inactive'} /> },
          ...(canWrite
            ? [
                {
                  title: 'Actions',
                  render: (_: unknown, room: Room) => (
                    <RowActions
                      name={`room ${room.roomNumber}`}
                      onEdit={() => setEditing(room)}
                      onDelete={() =>
                        remove.ask({
                          title: `Delete room ${room.roomNumber}?`,
                          description:
                            'A room that has never had a contract, invoice, reading or repair request is deleted permanently, ' +
                            'together with its furniture. Otherwise the server refuses (BR-05): edit the room and turn Active off instead.',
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
          schema={roomSchema()}
          initialValues={{
            roomNumber: current?.roomNumber ?? '',
            floor: current?.floor ?? 1,
            capacity: current?.capacity ?? 4,
            monthlyRentPerPerson: current?.monthlyRentPerPerson,
            isActive: current?.isActive ?? true,
          }}
          fields={[
            { name: 'roomNumber', label: 'Room number' },
            { name: 'floor', label: 'Floor', kind: 'number' },
            {
              name: 'capacity',
              label: 'Capacity (people)',
              kind: 'number',
              hint: (values: RoomValues) => {
                const n = Number.isInteger(values.capacity) && values.capacity > 0 ? values.capacity : 0;
                if (!current) return `${n} bed${n === 1 ? '' : 's'} will be created automatically (D-103).`;
                const extra = Math.max(0, n - current.capacity);
                return (
                  `People in this room today: ${current.currentOccupants}. Capacity cannot go below the most overlapping contracts from today (BR-02).` +
                  (extra > 0 ? ` ${extra} bed${extra === 1 ? '' : 's'} will be created automatically.` : '')
                );
              },
            },
            { name: 'monthlyRentPerPerson', label: 'Monthly rent per person (VND)', kind: 'number' },
            ...(current ? [{ name: 'isActive' as const, label: 'Active', kind: 'switch' as const }] : []),
          ]}
          onSubmit={save.mutateAsync}
          onClose={() => setEditing(undefined)}
        />
      )}
    </>
  );
}
