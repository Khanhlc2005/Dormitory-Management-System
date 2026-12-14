import React, { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Card, Col, Row, Statistic } from 'antd';
import { useAuth } from '../../auth/AuthContext';
import { ListPage, MoneyText, formatVnd } from '../../components/common';
import { billingApi, type Invoice } from './api';
import { InvoiceDetailDrawer } from './InvoiceDetailDrawer';
import { InvoiceStatusTag } from './InvoiceStatusTag';

/**
 * Màn của Resident: hóa đơn của mình (server tự lọc theo tài khoản, D-75), số còn nợ, chi tiết từng hóa đơn.
 * Phạm vi hiện tại: chỉ phần hóa đơn. Giường/hợp đồng (API M1) và yêu cầu sửa chữa (M3) thêm sau.
 * Tổng còn nợ tính trên tối đa 100 hóa đơn gần nhất (đủ cho 1 cư dân trong phạm vi đồ án).
 */
export const MyDormPage: React.FC = () => {
  const { user } = useAuth();
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(10);
  const [selected, setSelected] = useState<number>();
  const query = { page, pageSize, sort: 'month', order: 'desc' as const };
  const invoices = useQuery({ queryKey: ['billing', 'my-invoices', query], queryFn: () => billingApi.invoices(query) });
  // Tổng còn nợ và số hóa đơn quá hạn tính trên mọi hóa đơn chưa hủy của cư dân
  const all = useQuery({ queryKey: ['billing', 'my-invoices', 'all'], queryFn: () => billingApi.invoices({ pageSize: 100 }) });
  const active = (all.data?.items ?? []).filter((i) => i.status !== 'Cancelled');
  const outstanding = active.reduce((sum, i) => sum + i.balance, 0);
  const overdue = active.filter((i) => i.isOverdue).length;
  const latest = invoices.data?.items[0];

  return (
    <>
      <Row gutter={16} style={{ marginBottom: 20 }}>
        <Col xs={24} md={8}>
          <Card style={{ borderColor: '#E2E8F0' }}>
            <Statistic title="Outstanding balance" value={formatVnd(outstanding)} valueStyle={{ color: outstanding > 0 ? '#B45309' : '#047857' }} />
          </Card>
        </Col>
        <Col xs={24} md={8}>
          <Card style={{ borderColor: '#E2E8F0' }}>
            <Statistic title="Overdue invoices" value={overdue} valueStyle={{ color: overdue > 0 ? '#B91C1C' : undefined }} />
          </Card>
        </Col>
        <Col xs={24} md={8}>
          <Card style={{ borderColor: '#E2E8F0' }}>
            <Statistic title="Room (latest invoice)" value={latest ? `${latest.buildingCode} · ${latest.roomNumber}` : '—'} />
          </Card>
        </Col>
      </Row>
      <ListPage<Invoice>
        header={{
          eyebrow: 'MY ACCOUNT',
          title: 'My dorm',
          subtitle: `Invoices of ${user?.fullName ?? 'my account'}. Click an invoice to see rent, electricity, water and payments.`,
        }}
        data={invoices.data}
        isLoading={invoices.isLoading}
        isError={invoices.isError}
        error={invoices.error}
        onRetry={() => void invoices.refetch()}
        rowKey="id"
        page={page}
        pageSize={pageSize}
        onPageChange={(p, s) => { setPage(p); setPageSize(s); }}
        onRowClick={(r) => setSelected(r.id)}
        emptyTitle="No invoices yet"
        emptyDescription="Invoices appear here after the finance officer generates them each month."
        columns={[
          { title: 'MONTH', dataIndex: 'month', render: (v: string) => <span className="tabular-nums" style={{ fontWeight: 600 }}>{v}</span> },
          { title: 'INVOICE', dataIndex: 'invoiceNo' },
          { title: 'TOTAL', align: 'right', render: (_, r) => <MoneyText amount={r.totalAmount} /> },
          { title: 'BALANCE', align: 'right', render: (_, r) => <MoneyText amount={r.status === 'Cancelled' ? 0 : r.balance} style={{ fontWeight: 600 }} /> },
          { title: 'DUE', dataIndex: 'dueDate', render: (v: string) => <span className="tabular-nums">{v}</span> },
          { title: 'STATUS', render: (_, r) => <InvoiceStatusTag invoice={r} /> },
        ]}
      />
      <InvoiceDetailDrawer invoiceId={selected} canManage={false} onClose={() => setSelected(undefined)} />
    </>
  );
};
