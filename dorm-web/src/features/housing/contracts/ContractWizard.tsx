import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Alert, Button, Descriptions, Input, Modal, Select, Space, Steps } from 'antd';
import { ErrorState, MoneyText } from '../../../components/common';
import { parseApiError } from '../../../api/client';
import { errorText, housingApi, useHousingMutation, type Building, type Room } from '../buildings/api';
import type { Resident } from '../residents/api';
import { contractApi } from './api';
import { ResidentSelect } from './ResidentSelect';
import { periodSchema } from './schemas';

const PERIOD_STEP = 1;
const ROOM_STEP = 2;

/**
 * Tạo hợp đồng (D-98, D-99): cư dân Approved → khoảng ngày → phòng còn chỗ ở mọi ngày của khoảng → xác nhận.
 * Không còn bước chọn giường. Chỉ mount khi đang mở.
 */
export function ContractWizard({ onClose }: { onClose: () => void }) {
  const [step, setStep] = useState(0);
  const [resident, setResident] = useState<Resident>();
  const [startDate, setStartDate] = useState('');
  const [endDate, setEndDate] = useState('');
  const [building, setBuilding] = useState<Building>();
  const [roomId, setRoomId] = useState<number>();

  const period = periodSchema.safeParse({ startDate, endDate });
  const periodError = startDate && endDate ? period.error?.issues[0]?.message : undefined;

  const buildings = useQuery({
    queryKey: ['housing', 'building-options'],
    queryFn: () => housingApi.buildings({ status: 'Active', pageSize: 100, sort: 'code', order: 'asc' }),
  });
  // Server chỉ trả phòng Active còn chỗ trong cả khoảng ngày (isAvailable, D-99).
  const rooms = useQuery({
    queryKey: ['housing', 'room-availability', building?.id, startDate, endDate],
    queryFn: () =>
      housingApi.rooms({
        buildingId: building!.id!,
        status: 'Active',
        from: startDate,
        to: endDate,
        available: true,
        pageSize: 100,
        sort: 'roomNumber',
        order: 'asc',
      }),
    enabled: Boolean(building) && period.success,
  });
  const room: Room | undefined = rooms.data?.items.find((r) => r.id === roomId);

  const create = useHousingMutation(() =>
    contractApi.create({ residentId: resident!.id, roomId: room!.id, startDate, endDate }),
  );

  const submit = () =>
    create.mutate(undefined, {
      onSuccess: onClose,
      onError: (error) => {
        // Phòng có thể vừa đầy do người khác: quay lại bước chọn phòng, danh sách đã được tải lại.
        if (parseApiError(error).status === 409) {
          setRoomId(undefined);
          setStep(ROOM_STEP);
        }
      },
    });

  const ready = [Boolean(resident), period.success, Boolean(room), Boolean(resident && room && period.success)];
  const last = ready.length - 1;

  return (
    <Modal
      open
      width={640}
      title="New contract"
      onCancel={onClose}
      mask={{ closable: false }}
      footer={
        <Space>
          <Button onClick={onClose}>Cancel</Button>
          {step > 0 && <Button onClick={() => setStep(step - 1)}>Back</Button>}
          {step < last ? (
            <Button type="primary" disabled={!ready[step]} onClick={() => setStep(step + 1)}>
              Next
            </Button>
          ) : (
            <Button type="primary" disabled={!ready[last]} loading={create.isPending} onClick={submit}>
              Create contract
            </Button>
          )}
        </Space>
      }
    >
      <Space orientation="vertical" size="middle" style={{ width: '100%' }}>
        <Steps
          size="small"
          current={step}
          items={[{ title: 'Resident' }, { title: 'Period' }, { title: 'Room' }, { title: 'Confirm' }]}
        />
        {create.isError && <Alert type="error" showIcon title={errorText(create.error)} />}

        {step === 0 && (
          <>
            <ResidentSelect
              status="Approved"
              placeholder="Search an approved resident"
              value={resident?.id}
              onChange={setResident}
              style={{ width: '100%' }}
            />
            <div style={{ color: '#64748B', fontSize: 13 }}>Only approved residents can receive a contract (BR-09).</div>
          </>
        )}

        {step === PERIOD_STEP && (
          <>
            <Space wrap>
              <label>
                Start date <Input type="date" value={startDate} onChange={(e) => { setStartDate(e.target.value); setRoomId(undefined); }} />
              </label>
              <label>
                End date <Input type="date" value={endDate} min={startDate} onChange={(e) => { setEndDate(e.target.value); setRoomId(undefined); }} />
              </label>
            </Space>
            {periodError && <Alert type="warning" showIcon title={periodError} />}
            <div style={{ color: '#64748B', fontSize: 13 }}>A contract lasts at most 12 months (BR-13).</div>
          </>
        )}

        {step === ROOM_STEP && (
          <>
            {(buildings.isError || rooms.isError) && <ErrorState error={buildings.error ?? rooms.error} />}
            <Select
              aria-label="Building"
              placeholder="Building"
              loading={buildings.isLoading}
              value={building?.id}
              onChange={(id) => {
                setBuilding(buildings.data?.items.find((b) => b.id === id));
                setRoomId(undefined);
              }}
              options={buildings.data?.items.map((b) => ({ value: b.id, label: `${b.code} · ${b.name}` }))}
              style={{ width: '100%' }}
            />
            <Select
              aria-label="Room"
              placeholder="Room with a free place"
              disabled={!building}
              loading={rooms.isFetching}
              value={room?.id}
              onChange={setRoomId}
              options={rooms.data?.items.map((r) => ({
                value: r.id,
                label: `${r.roomNumber} · ${r.currentOccupants} / ${r.capacity} places taken today`,
              }))}
              style={{ width: '100%' }}
            />
            {building && rooms.data?.items.length === 0 && (
              <Alert
                type="info"
                showIcon
                title={`No room in building ${building.code} has a free place from ${startDate} to ${endDate} (BR-11). Try another building or period.`}
              />
            )}
          </>
        )}

        {step === last && resident && room && (
          <Descriptions
            bordered
            size="small"
            column={1}
            items={[
              { key: 'resident', label: 'Resident', children: `${resident.fullName} (${resident.studentCode})` },
              { key: 'room', label: 'Room', children: `${building?.code} · ${room.roomNumber}` },
              { key: 'period', label: 'Period', children: `${startDate} → ${endDate}` },
              {
                key: 'rent',
                label: 'Monthly rent',
                children: (
                  <>
                    <MoneyText amount={room.monthlyRentPerPerson} /> (copied from the room price)
                  </>
                ),
              },
            ]}
          />
        )}
      </Space>
    </Modal>
  );
}
