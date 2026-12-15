import React, { useState } from 'react';
import { ThunderboltOutlined } from '@ant-design/icons';
import { useQuery } from '@tanstack/react-query';
import { Button, Input, Select, Switch, Space } from 'antd';
import { useAuth } from '../../auth/AuthContext';
import { ROLES } from '../../auth/roles';
import { ListPage, MoneyText } from '../../components/common';
import { billingApi, type Invoice, type InvoiceStatus } from './api';
import { GenerateInvoicesModal } from './GenerateInvoicesModal';
import { InvoiceDetailDrawer } from './InvoiceDetailDrawer';
import { InvoiceStatusTag } from './InvoiceStatusTag';

const SORTS = [
  { value: 'month:desc', label: 'Newest month' },
  { value: 'dueDate:asc', label: 'Due date' },
  { value: 'total:desc', label: 'Highest total' },
  { value: 'invoiceNo:asc', label: 'Invoice no.' },
];

/** UC12–UC14: danh sách hóa đơn, sinh hóa đơn tháng, xem chi tiết, thanh toán, hủy. */
export const InvoicesPage: React.FC = () => {
  const { user } = useAuth();
  const isFinance = user?.role === ROLES.FinanceOfficer;
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(10);
  const [month, setMonth] = useState<string>();
  const [status, setStatus] = useState<InvoiceStatus>();
  const [overdue, setOverdue] = useState(false);
  const [search, setSearch] = useState('');
  const [sort, setSort] = useState('month:desc');
  const [selected, setSelected] = useState<number>();
  const [generating, setGenerating] = useState(false);

  const [sortField, order] = sort.split(':') as [string, 'asc' | 'desc'];
  const query = {
    page, pageSize, month, status, overdue: overdue || undefined, search: search || undefined, sort: sortField, order,
  };
  const invoices = useQuery({ queryKey: ['billing', 'invoices', query], queryFn: () => billingApi.invoices(query) });
  const reset = () => setPage(1);

  return (
    <>
      <ListPage<Invoice>
        header={{
          eyebrow: 'BILLING',
          title: 'Invoices & payments',
          subtitle: 'Generate monthly invoices and record payments.',
          actions: isFinance && (
            <Button type="primary" icon={<ThunderboltOutlined />} onClick={() => setGenerating(true)}>Generate invoices</Button>
          ),
        }}
        filters={
          <>
            <Input.Search allowClear placeholder="Invoice no., resident or room" maxLength={100} style={{ width: 260 }}
              onSearch={(v) => { setSearch(v.trim()); reset(); }} />
            <Input allowClear placeholder="Month (yyyy-MM)" style={{ width: 160 }}
              onChange={(e) => { const v = e.target.value.trim(); setMonth(/^\d{4}-\d{2}$/.test(v) ? v : undefined); reset(); }} />
            <Select allowClear placeholder="All statuses" style={{ width: 160 }} value={status}
              onChange={(v) => { setStatus(v); reset(); }}
              options={['Unpaid', 'PartiallyPaid', 'Paid', 'Cancelled'].map((v) => ({ value: v, label: v === 'PartiallyPaid' ? 'Partially paid' : v }))} />
            <Space size={6}>
              <Switch size="small" checked={overdue} onChange={(v) => { setOverdue(v); reset(); }} />
              <span style={{ fontSize: 13 }}>Overdue only</span>
            </Space>
            <Select aria-label="Sort" style={{ width: 170 }} value={sort} onChange={(v) => { setSort(v); reset(); }} options={SORTS} />
          </>
        }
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
        emptyTitle="No invoices"
        emptyDescription={isFinance ? 'Generate invoices for a month that has ended.' : undefined}
        columns={[
          { title: 'INVOICE', dataIndex: 'invoiceNo', render: (v: string) => <span className="tabular-nums" style={{ fontWeight: 600, color: '#1E3A8A' }}>{v}</span> },
          { title: 'MONTH', dataIndex: 'month', render: (v: string) => <span className="tabular-nums">{v}</span> },
          { title: 'RESIDENT', dataIndex: 'residentName' },
          { title: 'ROOM', render: (_, r) => <span className="tabular-nums">{r.buildingCode} · {r.roomNumber}</span> },
          { title: 'TOTAL', align: 'right', render: (_, r) => <MoneyText amount={r.totalAmount} /> },
          { title: 'BALANCE', align: 'right', render: (_, r) => <MoneyText amount={r.status === 'Cancelled' ? 0 : r.balance} style={{ fontWeight: 600 }} /> },
          { title: 'DUE', dataIndex: 'dueDate', render: (v: string) => <span className="tabular-nums">{v}</span> },
          { title: 'STATUS', render: (_, r) => <InvoiceStatusTag invoice={r} /> },
        ]}
      />
      {generating && <GenerateInvoicesModal onClose={() => setGenerating(false)} />}
      <InvoiceDetailDrawer invoiceId={selected} canManage={isFinance} onClose={() => setSelected(undefined)} />
    </>
  );
};
