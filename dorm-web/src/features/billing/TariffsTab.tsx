import React, { useState } from 'react';
import { PlusOutlined } from '@ant-design/icons';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Alert, Button, Form, Input, InputNumber, Modal, Select, message } from 'antd';
import { ListPage, MoneyText, StatusTag } from '../../components/common';
import { billingApi, errorText, todayVn, type Tariff, type UtilityType } from './api';

/** UC08: bảng giá điện nước. Tạo tariff mới thì tariff hiện hành cùng loại tự đóng lại. */
export const TariffsTab: React.FC<{ canWrite: boolean }> = ({ canWrite }) => {
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(10);
  const [type, setType] = useState<UtilityType>();
  const [creating, setCreating] = useState(false);
  // Không gửi sort: mặc định của server là ngày hiệu lực mới nhất trước
  const query = { page, pageSize, utilityType: type };
  const tariffs = useQuery({ queryKey: ['billing', 'tariffs', query], queryFn: () => billingApi.tariffs(query) });

  return (
    <>
      <ListPage<Tariff>
        header={{
          title: 'Tariffs',
          subtitle: 'Unit prices by utility type. A reading uses the tariff in effect on the 1st of its month (BR-18).',
          actions: canWrite && <Button type="primary" icon={<PlusOutlined />} onClick={() => setCreating(true)}>New tariff</Button>,
        }}
        filters={
          <Select allowClear placeholder="All types" style={{ width: 150 }} value={type}
            onChange={(v) => { setType(v); setPage(1); }}
            options={[{ value: 'Electricity' }, { value: 'Water' }]} />
        }
        data={tariffs.data}
        isLoading={tariffs.isLoading}
        isError={tariffs.isError}
        error={tariffs.error}
        onRetry={() => void tariffs.refetch()}
        rowKey="id"
        page={page}
        pageSize={pageSize}
        onPageChange={(p, s) => { setPage(p); setPageSize(s); }}
        columns={[
          { title: 'CODE', dataIndex: 'code', render: (v: string) => <span style={{ fontWeight: 600 }}>{v}</span> },
          { title: 'TYPE', dataIndex: 'utilityType' },
          { title: 'UNIT PRICE', align: 'right', render: (_, t) => <MoneyText amount={t.unitPrice} /> },
          { title: 'FROM', dataIndex: 'effectiveFrom', render: (v: string) => <span className="tabular-nums">{v}</span> },
          { title: 'TO', dataIndex: 'effectiveTo', render: (v: string | null) => <span className="tabular-nums">{v ?? '—'}</span> },
          // Chưa tới ngày hiệu lực -> Upcoming, không gộp vào Expired (review PR #43 điểm 1)
          { title: 'STATUS', render: (_, t) => t.isCurrent ? <StatusTag status="Active" label="Current" />
            : t.effectiveFrom > todayVn() ? <StatusTag status="Pending" label="Upcoming" />
            : <StatusTag status="Expired" label="Expired" /> },
        ]}
      />
      {creating && <TariffFormModal onClose={() => setCreating(false)} />}
    </>
  );
};

const TariffFormModal: React.FC<{ onClose: () => void }> = ({ onClose }) => {
  const [form] = Form.useForm();
  const queryClient = useQueryClient();
  const save = useMutation({
    mutationFn: (v: { code: string; utilityType: UtilityType; unitPrice: number; effectiveFrom: string }) => billingApi.createTariff(v),
    onSuccess: () => {
      message.success('Tariff created.');
      void queryClient.invalidateQueries({ queryKey: ['billing', 'tariffs'] });
      onClose();
    },
  });
  return (
    <Modal open title="New tariff" okText="Save" okButtonProps={{ loading: save.isPending }} onOk={() => form.submit()} onCancel={onClose} destroyOnHidden>
      {save.isError && <Alert type="error" showIcon title={errorText(save.error)} style={{ marginBottom: 16 }} />}
      <Form form={form} layout="vertical" initialValues={{ utilityType: 'Electricity' }} onFinish={(v) => save.mutate(v)}>
        <Form.Item name="code" label="Code" rules={[{ required: true, max: 20 }]}><Input /></Form.Item>
        <Form.Item name="utilityType" label="Type" rules={[{ required: true }]}>
          <Select options={[{ value: 'Electricity' }, { value: 'Water' }]} />
        </Form.Item>
        <Form.Item name="unitPrice" label="Unit price (VND)" rules={[
          { required: true, message: 'Please enter the unit price.' },
          // Báo lỗi thay vì để InputNumber tự đổi 0 thành 1 (kiểm thử giao diện T3)
          { type: 'number', min: 1, message: 'Unit price must be greater than 0.' },
        ]}>
          <InputNumber precision={0} style={{ width: '100%' }} />
        </Form.Item>
        <Form.Item name="effectiveFrom" label="Effective from" extra="Today or later. The current tariff of the same type ends the day before."
          rules={[{ required: true, message: 'Please select a date.' }]}>
          <Input type="date" />
        </Form.Item>
      </Form>
    </Modal>
  );
};
