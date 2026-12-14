import React, { useEffect, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Alert, Form, Input, InputNumber, Modal, Select, message } from 'antd';
import { billingApi, errorText, MONTH_PATTERN, previousMonth, type Reading, type UtilityType } from './api';

interface Props {
  reading?: Reading;
  onClose: () => void;
}

interface Values {
  roomId?: number;
  month: string;
  utilityType: UtilityType;
  previousReading?: number | null;
  currentReading: number;
  readingDate: string;
}

/** UC09: ghi chỉ số mới hoặc sửa CurrentReading/ReadingDate. Server kiểm BR-18 → BR-24. */
export const ReadingFormModal: React.FC<Props> = ({ reading, onClose }) => {
  const [form] = Form.useForm<Values>();
  const [typed, setTyped] = useState('');
  const [roomSearch, setRoomSearch] = useState('');
  // Chờ 300 ms sau lần gõ cuối mới gọi API tìm phòng
  useEffect(() => {
    const timer = setTimeout(() => setRoomSearch(typed.trim()), 300);
    return () => clearTimeout(timer);
  }, [typed]);
  const queryClient = useQueryClient();
  const rooms = useQuery({ queryKey: ['billing', 'rooms', roomSearch], queryFn: () => billingApi.rooms(roomSearch), enabled: !reading });

  const save = useMutation({
    mutationFn: (v: Values) =>
      reading
        ? billingApi.updateReading(reading.id, { currentReading: v.currentReading, readingDate: v.readingDate })
        : billingApi.createReading({
            roomId: v.roomId!, month: v.month, utilityType: v.utilityType,
            previousReading: v.previousReading ?? null, currentReading: v.currentReading, readingDate: v.readingDate,
          }),
    onSuccess: () => {
      message.success(reading ? 'Reading updated.' : 'Reading recorded.');
      void queryClient.invalidateQueries({ queryKey: ['billing'] });
      onClose();
    },
  });

  const initial: Partial<Values> = reading
    ? { month: reading.month, utilityType: reading.utilityType, previousReading: reading.previousReading,
        currentReading: reading.currentReading, readingDate: reading.readingDate }
    : { month: previousMonth(), utilityType: 'Electricity' };

  return (
    <Modal
      open
      title={reading ? `Edit reading · ${reading.buildingCode} ${reading.roomNumber} · ${reading.month}` : 'Record reading'}
      okText="Save"
      okButtonProps={{ loading: save.isPending }}
      onOk={() => form.submit()}
      onCancel={onClose}
      destroyOnHidden
    >
      {save.isError && <Alert type="error" showIcon title={errorText(save.error)} style={{ marginBottom: 16 }} />}
      <Form form={form} layout="vertical" initialValues={initial} onFinish={(v) => save.mutate(v)}>
        {!reading && (
          <Form.Item name="roomId" label="Room" rules={[{ required: true, message: 'Please select a room.' }]}>
            <Select
              showSearch
              filterOption={false}
              onSearch={setTyped}
              loading={rooms.isLoading}
              placeholder="Search room number"
              options={rooms.data?.items.map((r) => ({ value: r.id, label: `${r.buildingCode} · ${r.roomNumber}` }))}
            />
          </Form.Item>
        )}
        <Form.Item name="month" label="Month (yyyy-MM)"
          rules={[{ required: true, pattern: MONTH_PATTERN, message: 'Month must be in yyyy-MM format.' }]}>
          <Input disabled={Boolean(reading)} />
        </Form.Item>
        <Form.Item name="utilityType" label="Type" rules={[{ required: true }]}>
          <Select disabled={Boolean(reading)} options={[{ value: 'Electricity' }, { value: 'Water' }]} />
        </Form.Item>
        <Form.Item name="previousReading" label="Previous reading"
          extra={reading ? undefined : 'Leave empty to use the last current reading (BR-21). Required for the first reading of a room.'}>
          <InputNumber min={0} precision={2} style={{ width: '100%' }} disabled={Boolean(reading)} />
        </Form.Item>
        <Form.Item name="currentReading" label="Current reading" rules={[{ required: true, message: 'Please enter the current reading.' }]}>
          <InputNumber min={0} precision={2} style={{ width: '100%' }} />
        </Form.Item>
        <Form.Item name="readingDate" label="Reading date" extra="From the 1st of the month to the 5th of the next month, not in the future (BR-22)."
          rules={[{ required: true, message: 'Please select the reading date.' }]}>
          <Input type="date" />
        </Form.Item>
      </Form>
    </Modal>
  );
};
