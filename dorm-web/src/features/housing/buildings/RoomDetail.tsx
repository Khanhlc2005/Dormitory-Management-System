import { useState } from 'react';
import { PlusOutlined, SwapOutlined } from '@ant-design/icons';
import { useQuery } from '@tanstack/react-query';
import { Alert, Button, Card, Descriptions, InputNumber, Modal, Space, Table, Tag } from 'antd';
import { Link } from 'react-router-dom';
import { ErrorState, LoadingState, MoneyText, StatusTag } from '../../../components/common';
import { PageHeader } from '../../../layouts/PageHeader';
import { errorText, housingApi, useHousingMutation, type Furniture } from './api';
import { EntityFormModal } from './EntityFormModal';
import { RowActions } from './listControls';
import { useConfirmDelete } from './listHooks';
import { furnitureSchema, type FurnitureValues } from './schemas';

const isBed = (name: string) => name.toLowerCase() === 'bed';
const otherStatus = (status: string) => (status === 'Available' ? 'Broken' : 'Available');

/** Chi tiết phòng: thông tin, chỗ ở theo Capacity (D-99) và bảng nội thất (D-100). */
export function RoomDetail({ roomId, canWrite }: { roomId: number; canWrite: boolean }) {
  const room = useQuery({ queryKey: ['housing', 'room', roomId], queryFn: () => housingApi.room(roomId) });
  const furniture = useQuery({
    queryKey: ['housing', 'furniture', roomId],
    queryFn: () => housingApi.furniture(roomId),
  });
  const remove = useConfirmDelete();
  const [adding, setAdding] = useState(false);
  const [moving, setMoving] = useState<Furniture>();

  const add = useHousingMutation((values: FurnitureValues) => housingApi.addFurniture(roomId, values));
  const number = room.data?.roomNumber ?? '…';
  const bedTotal = (furniture.data ?? []).filter((f) => isBed(f.name)).reduce((sum, f) => sum + f.quantity, 0);
  const capacity = room.data?.capacity ?? 0;
  /** D-103: xóa dòng Bed không được làm tổng Bed (Available + Broken) nhỏ hơn Capacity. */
  const bedDeleteBlocked = (f: Furniture) =>
    isBed(f.name) && bedTotal - f.quantity < capacity
      ? `BR-01: A room needs at least ${capacity} Bed items (its Capacity). Deleting this row would leave ${bedTotal - f.quantity}. Lower the Capacity first.`
      : undefined;

  return (
    <>
      <PageHeader
        eyebrow="HOUSING"
        title={`Room ${number}`}
        breadcrumbItems={[
          { title: <Link to="/buildings">Buildings</Link> },
          {
            title: room.data ? (
              <Link to={`/buildings?buildingId=${room.data.buildingId}`}>{room.data.buildingCode}</Link>
            ) : (
              '…'
            ),
          },
          { title: number },
        ]}
      />
      {room.isError && <ErrorState error={room.error} onRetry={() => void room.refetch()} />}
      {room.data && (
        <Card style={{ marginBottom: 16 }}>
          <Descriptions
            size="small"
            column={{ xs: 1, sm: 2, lg: 4 }}
            items={[
              { key: 'floor', label: 'Floor', children: room.data.floor },
              {
                key: 'places',
                label: 'Places taken today',
                children: (
                  <Space>
                    <span className="tabular-nums">{`${room.data.currentOccupants} / ${room.data.capacity}`}</span>
                    {room.data.isOccupied && <Tag color="warning">Full</Tag>}
                  </Space>
                ),
              },
              { key: 'rent', label: 'Rent per person', children: <MoneyText amount={room.data.monthlyRentPerPerson} /> },
              { key: 'status', label: 'Status', children: <StatusTag status={room.data.isActive ? 'Active' : 'Inactive'} /> },
            ]}
          />
        </Card>
      )}

      <Card
        title="Furniture"
        extra={
          canWrite && (
            <Button type="primary" icon={<PlusOutlined />} onClick={() => setAdding(true)}>
              Add furniture
            </Button>
          )
        }
      >
        {remove.alert}
        {furniture.isLoading ? (
          <LoadingState rows={3} />
        ) : furniture.isError ? (
          <ErrorState error={furniture.error} onRetry={() => void furniture.refetch()} />
        ) : (
          <Table<Furniture>
            rowKey="id"
            size="small"
            pagination={false}
            dataSource={furniture.data}
            locale={{ emptyText: 'No furniture recorded for this room yet.' }}
            columns={[
              { title: 'Item', dataIndex: 'name' },
              { title: 'Quantity', dataIndex: 'quantity', align: 'right' },
              { title: 'Status', render: (_, f) => <StatusTag status={f.status} /> },
              ...(canWrite
                ? [
                    {
                      title: 'Actions',
                      render: (_: unknown, f: Furniture) => (
                        <Space>
                          <Button size="small" icon={<SwapOutlined />} onClick={() => setMoving(f)}>
                            {`Mark ${otherStatus(f.status).toLowerCase()}`}
                          </Button>
                          <RowActions
                            name={`furniture ${f.name}`}
                            onEdit={undefined}
                            deleteDisabledReason={bedDeleteBlocked(f)}
                            onDelete={() =>
                              remove.ask({
                                title: `Delete ${f.name} (${f.status})?`,
                                description: `All ${f.quantity} items in this row will be removed from the room.`,
                                run: () => housingApi.deleteFurniture(f.id),
                              })
                            }
                          />
                        </Space>
                      ),
                    },
                  ]
                : []),
            ]}
          />
        )}
      </Card>
      {remove.modal}

      {adding && (
        <EntityFormModal<FurnitureValues>
          title={`Add furniture to room ${number}`}
          schema={furnitureSchema}
          initialValues={{ name: '', quantity: 1, status: 'Available' }}
          fields={[
            { name: 'name', label: 'Item name' },
            { name: 'quantity', label: 'Quantity', kind: 'number', hint: 'The same name and status adds to the existing row.' },
            { name: 'status', label: 'Status', kind: 'select', options: ['Available', 'Broken'] },
          ]}
          onSubmit={add.mutateAsync}
          onClose={() => setAdding(false)}
        />
      )}
      {moving && <MoveFurnitureModal furniture={moving} onClose={() => setMoving(undefined)} />}
    </>
  );
}

/** Hỏi số lượng cần chuyển; server tự tách hoặc gộp dòng. Chỉ mount khi đang mở nên state tự reset. */
function MoveFurnitureModal({ furniture, onClose }: { furniture: Furniture; onClose: () => void }) {
  const target = otherStatus(furniture.status);
  const [quantity, setQuantity] = useState<number | null>(furniture.quantity);
  const move = useHousingMutation((count: number) => housingApi.moveFurniture(furniture.id, target, count));
  const valid = quantity !== null && Number.isInteger(quantity) && quantity >= 1 && quantity <= furniture.quantity;

  return (
    <Modal
      open
      title={`Mark ${furniture.name} as ${target}`}
      okText={`Mark ${target.toLowerCase()}`}
      cancelText="Cancel"
      okButtonProps={{ disabled: !valid, loading: move.isPending }}
      onCancel={onClose}
      onOk={() => move.mutate(quantity as number, { onSuccess: onClose })}
      mask={{ closable: false }}
    >
      <Space orientation="vertical" style={{ width: '100%' }}>
        {move.isError && <Alert type="error" showIcon title={errorText(move.error)} />}
        <label>
          How many of the {furniture.quantity} {furniture.status.toLowerCase()} items?{' '}
          <InputNumber min={1} max={furniture.quantity} precision={0} value={quantity} onChange={setQuantity} />
        </label>
        <div style={{ color: '#64748B', fontSize: 13 }}>
          Moving only some items splits the row; they join the {target.toLowerCase()} row of the same name if there is one.
        </div>
      </Space>
    </Modal>
  );
}
