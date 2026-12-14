import { useState } from 'react';
import { PlusOutlined } from '@ant-design/icons';
import { useQuery } from '@tanstack/react-query';
import { Button } from 'antd';
import { ListPage, StatusTag } from '../../../components/common';
import { housingApi, useHousingMutation, type Building } from './api';
import { EntityFormModal } from './EntityFormModal';
import { ListFilters, RowActions } from './listControls';
import { useClampPage, useConfirmDelete, useListState } from './listHooks';
import { buildingSchema, type BuildingValues } from './schemas';

export function BuildingList({ canWrite, onOpen }: { canWrite: boolean; onOpen: (id: number) => void }) {
  const list = useListState('code:asc');
  const params = { ...list.query, isActive: list.status ? list.status === 'Active' : undefined };
  const { data, isLoading, isError, error, refetch } = useQuery({
    queryKey: ['housing', 'buildings', params],
    queryFn: () => housingApi.buildings(params),
  });
  useClampPage(list, data);
  const remove = useConfirmDelete();
  const [editing, setEditing] = useState<Building | 'new'>();
  const current = editing === 'new' ? undefined : editing;

  const save = useHousingMutation(({ isActive, address, ...values }: BuildingValues) => {
    const body = { ...values, address: address || null };
    return current ? housingApi.updateBuilding(current.id, { ...body, isActive }) : housingApi.createBuilding(body);
  });

  return (
    <>
      <ListPage<Building>
        header={{
          eyebrow: 'HOUSING',
          title: 'Buildings & rooms',
          subtitle: 'Select a building to view its rooms and beds.',
          actions: canWrite && (
            <Button type="primary" icon={<PlusOutlined />} onClick={() => setEditing('new')}>
              New building
            </Button>
          ),
        }}
        filters={
          <>
            {remove.alert}
            <ListFilters
              list={list}
              searchPlaceholder="Code or name"
              statuses={['Active', 'Inactive']}
              sorts={[
                { value: 'code:asc', label: 'Code A → Z' },
                { value: 'code:desc', label: 'Code Z → A' },
                { value: 'name:asc', label: 'Name A → Z' },
                { value: 'createdAt:desc', label: 'Newest first' },
              ]}
            />
          </>
        }
        rowKey="id"
        data={data}
        isLoading={isLoading}
        isError={isError}
        error={error}
        onRetry={() => void refetch()}
        page={list.page}
        pageSize={list.pageSize}
        onPageChange={list.setPage}
        onRowClick={(building) => onOpen(building.id)}
        emptyTitle="No buildings found"
        columns={[
          {
            title: 'Code',
            dataIndex: 'code',
            render: (code: string, building) => (
              <Button type="link" style={{ padding: 0 }} aria-label={`Open building ${code}`} onClick={(e) => { e.stopPropagation(); onOpen(building.id); }}>
                {code}
              </Button>
            ),
          },
          { title: 'Name', dataIndex: 'name' },
          { title: 'Address', dataIndex: 'address', render: (value) => value || '—' },
          { title: 'Rooms', dataIndex: 'totalRooms', align: 'right' },
          { title: 'Beds', dataIndex: 'totalBeds', align: 'right' },
          { title: 'Status', render: (_, b) => <StatusTag status={b.isActive ? 'Active' : 'Inactive'} /> },
          ...(canWrite
            ? [
                {
                  title: 'Actions',
                  render: (_: unknown, b: Building) => (
                    <RowActions
                      name={`building ${b.code}`}
                      onEdit={() => setEditing(b)}
                      deleteDisabledReason={!b.isActive && b.totalRooms > 0 ? 'The building is already Inactive.' : undefined}
                      onDelete={() =>
                        remove.ask({
                          title: `Delete building ${b.code}?`,
                          description:
                            b.totalRooms === 0
                              ? 'The building has no rooms, so it will be permanently deleted.'
                              : 'The building has rooms, so it will be set to Inactive. This is not allowed while there are active contracts (BR-05).',
                          run: () => housingApi.deleteBuilding(b.id),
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
        <EntityFormModal<BuildingValues>
          title={current ? `Edit building ${current.code}` : 'New building'}
          schema={buildingSchema}
          initialValues={{
            code: current?.code ?? '',
            name: current?.name ?? '',
            address: current?.address ?? '',
            isActive: current?.isActive ?? true,
          }}
          fields={[
            { name: 'code', label: 'Code' },
            { name: 'name', label: 'Name' },
            { name: 'address', label: 'Address' },
            ...(current ? [{ name: 'isActive' as const, label: 'Active', kind: 'switch' as const }] : []),
          ]}
          onSubmit={save.mutateAsync}
          onClose={() => setEditing(undefined)}
        />
      )}
    </>
  );
}
