import React, { useState } from 'react';
import { DownloadOutlined, PlusOutlined, UploadOutlined } from '@ant-design/icons';
import { useQuery } from '@tanstack/react-query';
import { Button, Input, Select, Space, Tabs, Tag, Tooltip } from 'antd';
import { useAuth } from '../../auth/AuthContext';
import { ROLES } from '../../auth/roles';
import { ListPage, MoneyText } from '../../components/common';
import { billingApi, type Reading, type UtilityType } from './api';
import { ExportXmlModal } from './ExportXmlModal';
import { ImportXmlModal } from './ImportXmlModal';
import { ReadingFormModal } from './ReadingFormModal';
import { TariffsTab } from './TariffsTab';

const SORTS = [
  { value: 'month:desc', label: 'Newest month' },
  { value: 'month:asc', label: 'Oldest month' },
  { value: 'room:asc', label: 'Room' },
  { value: 'consumption:desc', label: 'Highest consumption' },
  { value: 'readingDate:desc', label: 'Latest reading date' },
];

const num = (value: number) => value.toLocaleString('en-US', { maximumFractionDigits: 2 });

/** UC09–UC11 và UC08: chỉ số điện nước, Import/Export XML, bảng giá. */
export const ReadingsPage: React.FC = () => {
  const { user } = useAuth();
  const canWrite = user?.role === ROLES.DormitoryAdmin || user?.role === ROLES.MaintenanceStaff;
  const canExport = canWrite || user?.role === ROLES.FinanceOfficer;

  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(10);
  const [month, setMonth] = useState<string>();
  const [type, setType] = useState<UtilityType>();
  const [search, setSearch] = useState('');
  const [sort, setSort] = useState('month:desc');
  const [editing, setEditing] = useState<Reading | 'new'>();
  const [importOpen, setImportOpen] = useState(false);
  const [exportOpen, setExportOpen] = useState(false);

  const [sortField, order] = sort.split(':') as [string, 'asc' | 'desc'];
  const query = { page, pageSize, month, utilityType: type, search: search || undefined, sort: sortField, order };
  const readings = useQuery({ queryKey: ['billing', 'readings', query], queryFn: () => billingApi.readings(query) });
  const reset = () => setPage(1);

  const readingsTab = (
    <ListPage<Reading>
      header={{
        title: 'Utility readings',
        subtitle: 'One reading per room, month and utility type (BR-19). Readings of a billed month are locked (BR-23).',
        actions: (
          <Space wrap>
            {canExport && <Button icon={<DownloadOutlined />} onClick={() => setExportOpen(true)}>Export XML</Button>}
            {canWrite && <Button icon={<UploadOutlined />} onClick={() => setImportOpen(true)}>Import XML</Button>}
            {canWrite && <Button type="primary" icon={<PlusOutlined />} onClick={() => setEditing('new')}>Record reading</Button>}
          </Space>
        ),
      }}
      filters={
        <>
          <Input.Search allowClear placeholder="Search room or building" maxLength={100} style={{ width: 240 }}
            onSearch={(v) => { setSearch(v.trim()); reset(); }} />
          <Input allowClear placeholder="Month (yyyy-MM)" style={{ width: 160 }}
            onChange={(e) => { const v = e.target.value.trim(); setMonth(/^\d{4}-\d{2}$/.test(v) ? v : undefined); reset(); }} />
          <Select allowClear placeholder="All types" style={{ width: 150 }} value={type}
            onChange={(v) => { setType(v); reset(); }}
            options={[{ value: 'Electricity', label: 'Electricity' }, { value: 'Water', label: 'Water' }]} />
          <Select aria-label="Sort" style={{ width: 200 }} value={sort} onChange={(v) => { setSort(v); reset(); }} options={SORTS} />
        </>
      }
      data={readings.data}
      isLoading={readings.isLoading}
      isError={readings.isError}
      error={readings.error}
      onRetry={() => void readings.refetch()}
      rowKey="id"
      page={page}
      pageSize={pageSize}
      onPageChange={(p, s) => { setPage(p); setPageSize(s); }}
      emptyTitle="No readings"
      emptyDescription="Record a reading or import an XML file."
      columns={[
        { title: 'MONTH', dataIndex: 'month', render: (v: string) => <span className="tabular-nums">{v}</span> },
        { title: 'ROOM', render: (_, r) => <span className="tabular-nums">{r.buildingCode} · {r.roomNumber}</span> },
        { title: 'TYPE', dataIndex: 'utilityType' },
        { title: 'PREVIOUS', align: 'right', render: (_, r) => <span className="tabular-nums">{num(r.previousReading)}</span> },
        { title: 'CURRENT', align: 'right', render: (_, r) => <span className="tabular-nums">{num(r.currentReading)}</span> },
        { title: 'USAGE', align: 'right', render: (_, r) => <span className="tabular-nums" style={{ fontWeight: 600 }}>{num(r.consumption)}</span> },
        { title: 'TARIFF', render: (_, r) => <span>{r.tariffCode} · <MoneyText amount={r.unitPrice} /></span> },
        { title: 'READER', dataIndex: 'readerName' },
        { title: 'DATE', dataIndex: 'readingDate', render: (v: string) => <span className="tabular-nums">{v}</span> },
        { title: 'SOURCE', dataIndex: 'source', render: (v: string) => <Tag>{v === 'XmlImport' ? 'XML' : 'Manual'}</Tag> },
        {
          title: '',
          render: (_, r) =>
            r.isLocked ? (
              <Tooltip title="The room has an active invoice for this month (BR-23)."><Tag color="default">Locked</Tag></Tooltip>
            ) : canWrite ? (
              <Button size="small" onClick={() => setEditing(r)}>Edit</Button>
            ) : null,
        },
      ]}
    />
  );

  return (
    <>
      <Tabs
        items={[
          { key: 'readings', label: 'Readings', children: readingsTab },
          { key: 'tariffs', label: 'Tariffs', children: <TariffsTab canWrite={user?.role === ROLES.FinanceOfficer} /> },
        ]}
      />
      {editing && <ReadingFormModal reading={editing === 'new' ? undefined : editing} onClose={() => setEditing(undefined)} />}
      {importOpen && <ImportXmlModal onClose={() => setImportOpen(false)} />}
      {exportOpen && <ExportXmlModal onClose={() => setExportOpen(false)} />}
    </>
  );
};
