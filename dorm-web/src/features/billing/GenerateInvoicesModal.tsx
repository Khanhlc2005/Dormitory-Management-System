import React from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { Alert, Descriptions, Form, Input, List, Modal } from 'antd';
import { formatVnd } from '../../components/common';
import { billingApi, errorText, MONTH_PATTERN, previousMonth } from './api';

/** UC12: sinh hóa đơn cho tháng đã kết thúc (BR-25). Chạy lại không tạo trùng (BR-30). */
export const GenerateInvoicesModal: React.FC<{ onClose: () => void }> = ({ onClose }) => {
  const [form] = Form.useForm<{ month: string }>();
  const queryClient = useQueryClient();
  const run = useMutation({
    mutationFn: ({ month }: { month: string }) => billingApi.generate(month),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: ['billing'] }),
  });
  const result = run.data;
  const total = result?.created.reduce((sum, i) => sum + i.totalAmount, 0) ?? 0;

  return (
    <Modal open width={620} title="Generate monthly invoices"
      okText={result ? 'Close' : 'Generate'} okButtonProps={{ loading: run.isPending }}
      onOk={() => (result ? onClose() : form.submit())} onCancel={onClose} destroyOnHidden>
      {run.isError && <Alert type="error" showIcon title={errorText(run.error)} style={{ marginBottom: 16 }} />}
      {!result && (
        <Form form={form} layout="vertical" initialValues={{ month: previousMonth() }} onFinish={(v) => run.mutate(v)}>
          <Form.Item name="month" label="Month (yyyy-MM)" extra="Only months that have ended. Contracts that already have an invoice are skipped."
            rules={[{ required: true, pattern: MONTH_PATTERN, message: 'Month must be in yyyy-MM format.' }]}>
            <Input />
          </Form.Item>
        </Form>
      )}
      {result && (
        <>
          <Descriptions size="small" column={2} bordered style={{ marginBottom: 16 }}
            items={[
              { label: 'Month', children: result.month },
              { label: 'New invoices', children: result.created.length },
              { label: 'Total billed', children: formatVnd(total) },
              { label: 'Skipped (already billed)', children: result.skipped },
            ]} />
          {result.missing.length > 0 && (
            <Alert type="warning" showIcon style={{ marginBottom: 12 }}
              title={`${result.missing.length} room(s) skipped: missing readings (BR-29)`}
              description={<List size="small" dataSource={result.missing}
                renderItem={(m) => <List.Item>{m.buildingCode} · {m.roomNumber}: no {m.missingTypes.join(' and ')} reading</List.Item>} />} />
          )}
          {result.vacant.length > 0 && (
            <Alert type="info" showIcon
              title={`${result.vacant.length} vacant room(s) with usage, not billed (BR-29)`}
              description={<List size="small" dataSource={result.vacant}
                renderItem={(v) => <List.Item>{v.buildingCode} · {v.roomNumber}: {v.electricityConsumption} kWh, {v.waterConsumption} m³</List.Item>} />} />
          )}
        </>
      )}
    </Modal>
  );
};
