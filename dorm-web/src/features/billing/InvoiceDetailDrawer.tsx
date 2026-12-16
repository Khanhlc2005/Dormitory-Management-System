import React, { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Alert, Button, Descriptions, Drawer, Form, Input, InputNumber, Modal, Select, Space, Table, Typography, message } from 'antd';
import { ConfirmModal, ErrorState, LoadingState, MoneyText, formatVnd } from '../../components/common';
import { billingApi, errorText, type InvoiceDetail, type InvoiceLine, type Payment } from './api';
import { InvoiceStatusTag } from './InvoiceStatusTag';

interface Props {
  invoiceId?: number;
  canManage: boolean;
  onClose: () => void;
}

const dateTime = (iso: string) =>
  new Intl.DateTimeFormat('en-GB', { timeZone: 'Asia/Ho_Chi_Minh', dateStyle: 'short', timeStyle: 'short' }).format(new Date(iso));

/** Chi tiết hóa đơn: các dòng (tiền phòng, điện, nước), lịch sử thanh toán; Finance ghi thanh toán / hủy. */
export const InvoiceDetailDrawer: React.FC<Props> = ({ invoiceId, canManage, onClose }) => {
  const queryClient = useQueryClient();
  const [paying, setPaying] = useState(false);
  const [cancelling, setCancelling] = useState(false);
  const detail = useQuery({
    queryKey: ['billing', 'invoice', invoiceId],
    queryFn: () => billingApi.invoice(invoiceId!),
    enabled: invoiceId !== undefined,
  });
  const cancel = useMutation({
    mutationFn: (reason: string) => billingApi.cancel(invoiceId!, reason),
    onSuccess: () => {
      message.success('Invoice cancelled.');
      setCancelling(false);
      void queryClient.invalidateQueries({ queryKey: ['billing'] });
    },
    onError: (e) => message.error(errorText(e)),
  });

  const d = detail.data;
  const inv = d?.invoice;
  const open = inv && inv.status !== 'Cancelled';

  return (
    <Drawer open={invoiceId !== undefined} onClose={onClose} width={640}
      title={inv ? <Space><span className="tabular-nums" style={{ fontWeight: 700 }}>{inv.invoiceNo}</span><InvoiceStatusTag invoice={inv} /></Space> : 'Invoice'}
      extra={canManage && open && (
        <Space>
          <Button danger disabled={inv.paidAmount > 0} title={inv.paidAmount > 0 ? 'Invoices with payments cannot be cancelled (BR-31).' : undefined}
            onClick={() => setCancelling(true)}>Cancel invoice</Button>
          <Button type="primary" disabled={inv.balance <= 0} onClick={() => setPaying(true)}>Record payment</Button>
        </Space>
      )}>
      {detail.isLoading && <LoadingState rows={6} />}
      {detail.isError && <ErrorState error={detail.error} onRetry={() => void detail.refetch()} />}
      {d && inv && (
        <>
          {inv.status === 'Cancelled' && <Alert type="warning" showIcon style={{ marginBottom: 16 }} title={`Cancelled: ${inv.cancelReason ?? ''}`} />}
          <Descriptions size="small" column={2} bordered style={{ marginBottom: 20 }}
            items={[
              { label: 'Resident', children: inv.residentName },
              { label: 'Room', children: `${inv.buildingCode} · ${inv.roomNumber}` },
              { label: 'Month', children: inv.month },
              { label: 'Issued', children: inv.issueDate },
              { label: 'Due', children: inv.dueDate },
              { label: 'Total', children: <MoneyText amount={inv.totalAmount} style={{ fontWeight: 600 }} /> },
              { label: 'Paid', children: <MoneyText amount={inv.paidAmount} /> },
              { label: 'Balance', children: <MoneyText amount={inv.status === 'Cancelled' ? 0 : inv.balance} style={{ fontWeight: 600 }} /> },
            ]} />

          <Typography.Title level={5}>Lines</Typography.Title>
          <Table<InvoiceLine> size="small" rowKey="id" pagination={false} dataSource={d.lines} style={{ marginBottom: 20 }}
            columns={[
              { title: 'ITEM', dataIndex: 'description' },
              { title: 'AMOUNT', align: 'right', render: (_, l) => <MoneyText amount={l.amount} /> },
            ]}
            summary={() => (
              <Table.Summary.Row>
                <Table.Summary.Cell index={0}><b>Total</b></Table.Summary.Cell>
                <Table.Summary.Cell index={1} align="right"><b>{formatVnd(inv.totalAmount)}</b></Table.Summary.Cell>
              </Table.Summary.Row>
            )} />

          <Typography.Title level={5}>Payments</Typography.Title>
          <Table<Payment> size="small" rowKey="id" pagination={false} dataSource={d.payments}
            locale={{ emptyText: 'No payments yet' }}
            columns={[
              { title: 'PAID AT', render: (_, p) => <span className="tabular-nums">{dateTime(p.paidAt)}</span> },
              { title: 'METHOD', render: (_, p) => (p.method === 'BankTransfer' ? `Bank transfer · ${p.referenceNo}` : 'Cash') },
              { title: 'BY', dataIndex: 'recordedByName' },
              { title: 'AMOUNT', align: 'right', render: (_, p) => <MoneyText amount={p.amount} /> },
            ]} />
        </>
      )}

      {paying && d && <PaymentModal detail={d} onClose={() => setPaying(false)} />}
      <ConfirmModal
        open={cancelling}
        title="Cancel this invoice?"
        description="The invoice is kept for history and excluded from reports. It can be generated again for the same month."
        requireReason
        reasonLabel="Reason (required)"
        reasonPlaceholder="Why is this invoice cancelled?"
        confirmText="Cancel invoice"
        cancelText="Back"
        danger
        loading={cancel.isPending}
        onConfirm={(reason?: string) => cancel.mutate(reason ?? '')}
        onCancel={() => setCancelling(false)}
      />
    </Drawer>
  );
};

/** UC14: 0 < số tiền ≤ còn nợ (BR-33); BankTransfer cần mã giao dịch (BR-34). PaidAt bỏ trống = bây giờ. */
const PaymentModal: React.FC<{ detail: InvoiceDetail; onClose: () => void }> = ({ detail, onClose }) => {
  const [form] = Form.useForm<{ amount: number; method: 'Cash' | 'BankTransfer'; referenceNo?: string; paidAt?: string }>();
  const method = Form.useWatch('method', form);
  const queryClient = useQueryClient();
  const pay = useMutation({
    mutationFn: (v: { amount: number; method: 'Cash' | 'BankTransfer'; referenceNo?: string; paidAt?: string }) =>
      billingApi.pay(detail.invoice.id, {
        ...v,
        // Đổi sang Cash thì bỏ mã giao dịch đã nhập trước đó
        referenceNo: v.method === 'BankTransfer' ? v.referenceNo?.trim() : undefined,
        // datetime-local là giờ máy; toISOString() gửi kèm "Z" (D-76)
        paidAt: v.paidAt ? new Date(v.paidAt).toISOString() : undefined,
      }),
    onSuccess: () => {
      message.success('Payment recorded.');
      void queryClient.invalidateQueries({ queryKey: ['billing'] });
      onClose();
    },
  });

  return (
    <Modal open title={`Record payment · ${detail.invoice.invoiceNo}`} okText="Save" okButtonProps={{ loading: pay.isPending }}
      onOk={() => form.submit()} onCancel={onClose} destroyOnHidden>
      {pay.isError && <Alert type="error" showIcon title={errorText(pay.error)} style={{ marginBottom: 16 }} />}
      <Form form={form} layout="vertical" initialValues={{ amount: detail.invoice.balance, method: 'Cash' }} onFinish={(v) => pay.mutate(v)}>
        <Form.Item name="amount" label="Amount (VND)" extra={`Outstanding: ${formatVnd(detail.invoice.balance)}`}
          rules={[
            { required: true, message: 'Please enter the amount.' },
            // Báo lỗi thay vì để InputNumber tự sửa số (kiểm thử giao diện I7)
            { type: 'number', min: 1, max: detail.invoice.balance, message: `Amount must be between 1 and ${formatVnd(detail.invoice.balance)}.` },
          ]}>
          <InputNumber precision={0} style={{ width: '100%' }} />
        </Form.Item>
        <Form.Item name="method" label="Method" rules={[{ required: true }]}>
          <Select options={[{ value: 'Cash', label: 'Cash' }, { value: 'BankTransfer', label: 'Bank transfer' }]} />
        </Form.Item>
        {method === 'BankTransfer' && (
          <Form.Item name="referenceNo" label="Reference no." rules={[{ required: true, max: 50, message: 'Required for bank transfers (BR-34).' }]}>
            <Input />
          </Form.Item>
        )}
        <Form.Item name="paidAt" label="Paid at" extra="Leave empty to use the current time. Cannot be before the issue date or in the future (BR-34).">
          <Input type="datetime-local" />
        </Form.Item>
      </Form>
    </Modal>
  );
};
