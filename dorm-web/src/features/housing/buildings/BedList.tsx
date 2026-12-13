import { useState } from 'react';
import { PlusOutlined } from '@ant-design/icons';
import { useQuery } from '@tanstack/react-query';
import { Alert, Button, Tooltip } from 'antd';
import { Link } from 'react-router-dom';
import { ListPage, StatusTag } from '../../../components/common';
import { housingApi, useHousingMutation, type Bed } from './api';
import { EntityFormModal } from './EntityFormModal';
import { ListFilters, RowActions } from './listControls';
import { useClampPage, useConfirmDelete, useListState } from './listHooks';
import { bedSchema, type BedValues } from './schemas';

/** Trạng thái tính ra: Occupied (có hợp đồng hiệu lực hôm nay, BR-06) / Maintenance / Available. */
const bedState = (bed: Bed) => (bed.isOccupied ? 'Occupied' : bed.status);

export function BedList({ roomId, canWrite }: { roomId: number; canWrite: boolean }) {
  const list = useListState('bedCode:asc');
  const room = useQuery({
    queryKey: ['housing', 'room', roomId],
    queryFn: () => housingApi.room(roomId),
  });

  // Một phòng có tối đa 20 giường và API trả cả danh sách, nên search/filter/sort/phân trang làm ở client.
  const search = list.search.toLowerCase();
  const matches = (room.data?.beds ?? [])
    .filter((b) => b.bedCode.toLowerCase().includes(search) && (!list.status || bedState(b) === list.status))
    .sort((a, b) => a.bedCode.localeCompare(b.bedCode) * (list.query.order === 'desc' ? -1 : 1));
  const data = room.data && {
    items: matches.slice((list.page - 1) * list.pageSize, list.page * list.pageSize),
    page: list.page,
    pageSize: list.pageSize,
    totalCount: matches.length,
  };
  useClampPage(list, data);

  const remove = useConfirmDelete();
  const [editing, setEditing] = useState<Bed | 'new'>();
  const current = editing === 'new' ? undefined : editing;
  const number = room.data?.roomNumber ?? '…';
  const bedCount = room.data?.beds.length ?? 0;
  const capacity = room.data?.capacity ?? 0;
  const full = Boolean(room.data) && bedCount >= capacity;

  const save = useHousingMutation((values: BedValues) =>
    current
      ? housingApi.updateBed(current.id, values)
      : housingApi.createBed(roomId, { bedCode: values.bedCode }),
  );

  return (
    <>
      <ListPage<Bed>
        header={{
          eyebrow: 'HOUSING',
          title: `Beds in room ${number}`,
          subtitle: room.data ? `${bedCount} / ${capacity} beds` : undefined,
          breadcrumbItems: [
            { title: <Link to="/buildings">Buildings</Link> },
            {
              title: room.data ? (
                <Link to={`/buildings?buildingId=${room.data.buildingId}`}>{room.data.buildingCode}</Link>
              ) : (
                '…'
              ),
            },
            { title: number },
          ],
          actions: canWrite && (
            <Tooltip title={full ? `BR-01: The room already has ${capacity} beds.` : undefined}>
              <Button type="primary" icon={<PlusOutlined />} disabled={!room.data || full} onClick={() => setEditing('new')}>
                Add bed
              </Button>
            </Tooltip>
          ),
        }}
        filters={
          <>
            {full && (
              <Alert
                type="warning"
                showIcon
                style={{ width: '100%' }}
                title={`The room is full: ${bedCount} / ${capacity} beds (BR-01).`}
                description={canWrite ? 'To add a bed, increase the room Capacity first.' : undefined}
              />
            )}
            {remove.alert}
            <ListFilters
              list={list}
              searchPlaceholder="Bed code"
              statuses={['Available', 'Occupied', 'Maintenance']}
              sorts={[
                { value: 'bedCode:asc', label: 'Bed code A → Z' },
                { value: 'bedCode:desc', label: 'Bed code Z → A' },
              ]}
            />
          </>
        }
        rowKey="id"
        data={data}
        isLoading={room.isLoading}
        isError={room.isError}
        error={room.error}
        onRetry={() => void room.refetch()}
        page={list.page}
        pageSize={list.pageSize}
        onPageChange={list.setPage}
        emptyTitle="No beds found"
        columns={[
          { title: 'Bed', dataIndex: 'bedCode' },
          { title: 'Status', render: (_, bed) => <StatusTag status={bedState(bed)} /> },
          ...(canWrite
            ? [
                {
                  title: 'Actions',
                  render: (_: unknown, bed: Bed) => (
                    <RowActions
                      name={`bed ${bed.bedCode}`}
                      onEdit={() => setEditing(bed)}
                      onDelete={() =>
                        remove.ask({
                          title: `Delete bed ${bed.bedCode}?`,
                          description: 'A bed that has had a contract cannot be deleted. Change it to Maintenance instead.',
                          run: () => housingApi.deleteBed(bed.id),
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
        <EntityFormModal<BedValues>
          title={current ? `Edit bed ${current.bedCode}` : `Add bed to room ${number}`}
          schema={bedSchema}
          initialValues={{
            bedCode: current?.bedCode ?? '',
            status: current?.status === 'Maintenance' ? 'Maintenance' : 'Available',
          }}
          fields={[
            { name: 'bedCode', label: 'Bed code' },
            ...(current
              ? [{ name: 'status' as const, label: 'Status', kind: 'select' as const, options: ['Available', 'Maintenance'] }]
              : []),
          ]}
          onSubmit={save.mutateAsync}
          onClose={() => setEditing(undefined)}
        />
      )}
    </>
  );
}
