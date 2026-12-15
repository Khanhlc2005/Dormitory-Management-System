import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Alert, Button, Descriptions, Input, Modal, Radio, Select, Space, Steps } from 'antd';
import { ErrorState, LoadingState, MoneyText } from '../../../components/common';
import { parseApiError } from '../../../api/client';
import { errorText, housingApi, useHousingMutation, type Bed, type Building, type Room } from '../buildings/api';
import type { Resident } from '../residents/api';
import { contractApi } from './api';
import { ResidentSelect } from './ResidentSelect';
import { periodSchema } from './schemas';

const PERIOD_STEP = 2;

function unavailableReason(bed: Bed): string | undefined {
  if (bed.status === 'Maintenance') return 'Under maintenance (BR-04)';
  if (bed.isAvailable === false) return 'Assigned during this period (BR-11)';
  return undefined;
}

/** Tạo hợp đồng: cư dân Approved → phòng → khoảng ngày và giường trống → xác nhận. Chỉ mount khi đang mở. */
export function ContractWizard({ onClose }: { onClose: () => void }) {
  const [step, setStep] = useState(0);
  const [resident, setResident] = useState<Resident>();
  const [building, setBuilding] = useState<Building>();
  const [room, setRoom] = useState<Room>();
  const [startDate, setStartDate] = useState('');
  const [endDate, setEndDate] = useState('');
  const [bedId, setBedId] = useState<number>();

  const buildings = useQuery({
    queryKey: ['housing', 'building-options'],
    queryFn: () => housingApi.buildings({ isActive: true, pageSize: 100, sort: 'code', order: 'asc' }),
  });
  const rooms = useQuery({
    queryKey: ['housing', 'room-options', building?.id],
    queryFn: () => housingApi.rooms({ buildingId: building!.id!, isActive: true, pageSize: 100, sort: 'roomNumber', order: 'asc' }),
    enabled: Boolean(building),
  });

  const period = periodSchema.safeParse({ startDate, endDate });
  const periodError = startDate && endDate ? period.error?.issues[0]?.message : undefined;
  const beds = useQuery({
    queryKey: ['housing', 'bed-availability', room?.id, startDate, endDate],
    queryFn: () => housingApi.beds(room!.id!, startDate, endDate),
    enabled: Boolean(room) && period.success,
  });
  const bed = beds.data?.find((b) => b.id === bedId && !unavailableReason(b));

  const create = useHousingMutation(() =>
    contractApi.create({ residentId: resident!.id, bedId: bed!.id, startDate, endDate }),
  );

  const submit = () =>
    create.mutate(undefined, {
      onSuccess: onClose,
      onError: (error) => {
        // Giường có thể vừa bị người khác lấy: quay lại bước chọn giường, danh sách đã được tải lại.
        if (parseApiError(error).status === 409) {
          setBedId(undefined);
          setStep(PERIOD_STEP);
        }
      },
    });

  const ready = [Boolean(resident), Boolean(room), Boolean(bed), Boolean(resident && bed && period.success)];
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
          items={[{ title: 'Resident' }, { title: 'Room' }, { title: 'Period & bed' }, { title: 'Confirm' }]}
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

        {step === 1 && (
          <>
            {(buildings.isError || rooms.isError) && <ErrorState error={buildings.error ?? rooms.error} />}
            <Select
              aria-label="Building"
              placeholder="Building"
              loading={buildings.isLoading}
              value={building?.id}
              onChange={(id) => {
                setBuilding(buildings.data?.items.find((b) => b.id === id));
                setRoom(undefined);
                setBedId(undefined);
              }}
              options={buildings.data?.items.map((b) => ({ value: b.id, label: `${b.code} · ${b.name}` }))}
              style={{ width: '100%' }}
            />
            <Select
              aria-label="Room"
              placeholder="Room"
              disabled={!building}
              loading={rooms.isFetching}
              value={room?.id}
              onChange={(id) => {
                setRoom(rooms.data?.items.find((r) => r.id === id));
                setBedId(undefined);
              }}
              options={rooms.data?.items.map((r) => ({ value: r.id, label: r.roomNumber }))}
              style={{ width: '100%' }}
            />
          </>
        )}

        {step === PERIOD_STEP && (
          <>
            <Space wrap>
              <label>
                Start date <Input type="date" value={startDate} onChange={(e) => setStartDate(e.target.value)} />
              </label>
              <label>
                End date <Input type="date" value={endDate} min={startDate} onChange={(e) => setEndDate(e.target.value)} />
              </label>
            </Space>
            {periodError && <Alert type="warning" showIcon title={periodError} />}
            {!period.success ? (
              <div style={{ color: '#64748B' }}>Choose a valid period to see the free beds.</div>
            ) : beds.isLoading ? (
              <LoadingState rows={2} />
            ) : beds.isError ? (
              <ErrorState error={beds.error} onRetry={() => void beds.refetch()} />
            ) : beds.data?.length === 0 ? (
              <Alert type="info" showIcon title="This room has no beds." />
            ) : (
              <Radio.Group value={bed?.id} onChange={(e) => setBedId(e.target.value)}>
                <Space orientation="vertical">
                  {beds.data?.map((b) => (
                    <Radio key={b.id} value={b.id} disabled={Boolean(unavailableReason(b))}>
                      {b.bedCode}
                      {unavailableReason(b) && <span style={{ color: '#64748B' }}> — {unavailableReason(b)}</span>}
                    </Radio>
                  ))}
                </Space>
              </Radio.Group>
            )}
          </>
        )}

        {step === last && resident && room && bed && (
          <Descriptions
            bordered
            size="small"
            column={1}
            items={[
              { key: 'resident', label: 'Resident', children: `${resident.fullName} (${resident.studentCode})` },
              { key: 'bed', label: 'Bed', children: `${building?.code} · ${bed.bedCode}` },
              { key: 'period', label: 'Period', children: `${startDate} → ${endDate}` },
              {
                key: 'rent',
                label: 'Monthly rent',
                children: (
                  <>
                    <MoneyText amount={room.monthlyRentPerBed} /> (copied from the room price)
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
