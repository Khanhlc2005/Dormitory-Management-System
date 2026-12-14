import React from 'react';
import { useMutation, useQuery } from '@tanstack/react-query';
import { Alert, Form, Input, Modal, Select } from 'antd';
import { parseApiError } from '../../api/client';
import { billingApi, MONTH_PATTERN, previousMonth } from './api';

/** UC11: tải file XML chỉ số của 1 tháng (cùng XSD với import). */
export const ExportXmlModal: React.FC<{ onClose: () => void }> = ({ onClose }) => {
  const [form] = Form.useForm<{ month: string; buildingId?: number }>();
  const buildings = useQuery({ queryKey: ['billing', 'buildings'], queryFn: billingApi.buildings });

  const download = useMutation({
    mutationFn: async ({ month, buildingId }: { month: string; buildingId?: number }) => {
      const blob = await billingApi.exportXml(month, buildingId);
      const url = URL.createObjectURL(blob);
      // Gắn vào DOM và thu hồi URL sau khi click: Firefox/Safari cần vậy mới tải được
      const a = document.createElement('a');
      a.href = url;
      a.download = buildingId ? `readings-${month}-building-${buildingId}.xml` : `readings-${month}.xml`;
      document.body.appendChild(a);
      a.click();
      a.remove();
      setTimeout(() => URL.revokeObjectURL(url), 1000);
    },
    onSuccess: onClose,
  });

  // Lỗi của request blob là Blob JSON; chỉ cần status để báo dễ hiểu.
  const failure = download.isError
    ? parseApiError(download.error).status === 404
      ? 'No readings for this month.'
      : 'The readings cannot be exported. Filter by building or check that every reader has a staff code.'
    : undefined;

  return (
    <Modal open title="Export readings to XML" okText="Download" okButtonProps={{ loading: download.isPending }}
      onOk={() => form.submit()} onCancel={onClose} destroyOnHidden>
      {failure && <Alert type="error" showIcon title={failure} style={{ marginBottom: 16 }} />}
      <Form form={form} layout="vertical" initialValues={{ month: previousMonth() }} onFinish={(v) => download.mutate(v)}>
        <Form.Item name="month" label="Month (yyyy-MM)" rules={[{ required: true, pattern: MONTH_PATTERN, message: 'Month must be in yyyy-MM format.' }]}>
          <Input />
        </Form.Item>
        <Form.Item name="buildingId" label="Building" extra="Optional. One file holds at most 500 readings.">
          <Select allowClear placeholder="All buildings" loading={buildings.isLoading}
            options={buildings.data?.items.map((b) => ({ value: b.id, label: `${b.code} · ${b.name}` }))} />
        </Form.Item>
      </Form>
    </Modal>
  );
};
