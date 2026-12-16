import React, { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Button, Input, Modal, Select } from 'antd';
import type { TableProps } from 'antd';
import { ListPage, StatusTag } from '../../components/common';
import { serviceApi, type AuditLogDto } from './serviceApi';
import { formatVnDateTime } from './utils';

const ENTITY_OPTIONS = [
  'MaintenanceRequest',
  'Assignment',
  'RequestStatusHistory',
  'Building',
  'Room',
  'RoomFurniture',
  'Resident',
  'Contract',
  'Tariff',
  'UtilityReading',
  'Invoice',
  'Payment',
  'AppUser',
].map((name) => ({ value: name, label: name }));

function summarizeChange(oldJson: string | null, newJson: string | null): string {
  try {
    const oldObj = oldJson ? (JSON.parse(oldJson) as Record<string, unknown>) : null;
    const newObj = newJson ? (JSON.parse(newJson) as Record<string, unknown>) : null;

    if (oldObj && newObj) {
      const diffs = Object.keys(newObj)
        .slice(0, 3)
        .map((k) => `${k}: ${String(oldObj[k] ?? '—')} → ${String(newObj[k] ?? '—')}`);
      return diffs.join(' · ') || 'Updated';
    }
    if (newObj) {
      const pairs = Object.entries(newObj)
        .slice(0, 3)
        .map(([k, v]) => `${k}=${String(v ?? '—')}`);
      return pairs.join(' · ') || 'Created';
    }
    if (oldObj) {
      const pairs = Object.entries(oldObj)
        .slice(0, 3)
        .map(([k, v]) => `${k}=${String(v ?? '—')}`);
      return `Deleted (${pairs.join(' · ')})`;
    }
    return '—';
  } catch {
    return newJson || oldJson || '—';
  }
}

function prettyJson(raw: string | null): string {
  if (!raw) return '—';
  try {
    return JSON.stringify(JSON.parse(raw), null, 2);
  } catch {
    return raw;
  }
}

export const AuditLogPage: React.FC = () => {
  const [entityName, setEntityName] = useState<string | undefined>(undefined);
  const [userIdText, setUserIdText] = useState('');
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const [entityId, setEntityId] = useState('');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(10);
  const [selectedLog, setSelectedLog] = useState<AuditLogDto | null>(null);

  const parsedUserId = /^\d+$/.test(userIdText.trim()) ? Number(userIdText.trim()) : undefined;

  const { data, isLoading, isError, error, refetch } = useQuery({
    queryKey: ['audit-logs', { entityName, parsedUserId, fromDate, toDate, entityId, page, pageSize }],
    queryFn: () =>
      serviceApi.listAuditLogs({
        entityName,
        userId: parsedUserId,
        from: fromDate || undefined,
        to: toDate || undefined,
        entityId: entityId.trim() || undefined,
        page,
        pageSize,
      }),
  });

  const columns: TableProps<AuditLogDto>['columns'] = [
    {
      title: 'TIME',
      dataIndex: 'timestamp',
      key: 'timestamp',
      width: 155,
      render: (val: string) => (
        <span className="tabular-nums" style={{ fontSize: 12, color: '#334155' }}>
          {formatVnDateTime(val)}
        </span>
      ),
    },
    {
      title: 'USER',
      key: 'user',
      width: 190,
      render: (_, r) =>
        r.userFullName ? (
          <div>
            <div style={{ fontWeight: 500, color: '#0F172A', fontSize: 13 }}>{r.userFullName}</div>
            <div style={{ fontSize: 11, color: '#64748B' }}>{r.userEmail}</div>
          </div>
        ) : (
          <span style={{ color: '#94A3B8', fontSize: 12 }}>System / Seed</span>
        ),
    },
    {
      title: 'ACTION',
      dataIndex: 'action',
      key: 'action',
      width: 170,
      render: (action: string) => <StatusTag status={action} />,
    },
    {
      title: 'ENTITY',
      key: 'entity',
      width: 190,
      render: (_, r) => (
        <span className="tabular-nums" style={{ fontSize: 13 }}>
          <strong>{r.entityName}</strong> #{r.entityId}
        </span>
      ),
    },
    {
      title: 'CHANGE',
      key: 'change',
      render: (_, r) => (
        <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 8 }}>
          <span
            className="tabular-nums"
            style={{
              fontSize: 12,
              color: '#475569',
              maxWidth: 420,
              overflow: 'hidden',
              textOverflow: 'ellipsis',
              whiteSpace: 'nowrap',
            }}
          >
            {summarizeChange(r.oldValues, r.newValues)}
          </span>
          <Button type="link" size="small" onClick={() => setSelectedLog(r)}>
            Diff
          </Button>
        </div>
      ),
    },
  ];

  const resetFilters = () => {
    setEntityName(undefined);
    setUserIdText('');
    setFromDate('');
    setToDate('');
    setEntityId('');
    setPage(1);
  };

  return (
    <>
      <ListPage<AuditLogDto>
        header={{
          eyebrow: 'RECORDS',
          title: 'Audit log',
          subtitle:
            'Every change to residents, contracts, readings, invoices and repairs. Read-only (BR-41).',
        }}
        filters={
          <>
            <Select
              allowClear
              placeholder="All entities"
              value={entityName}
              onChange={(v) => {
                setEntityName(v);
                setPage(1);
              }}
              options={ENTITY_OPTIONS}
              style={{ width: 190 }}
            />
            <Input
              allowClear
              placeholder="User ID (e.g. 1)"
              value={userIdText}
              onChange={(e) => {
                setUserIdText(e.target.value);
                setPage(1);
              }}
              style={{ width: 140 }}
            />
            <Input
              type="date"
              value={fromDate}
              onChange={(e) => {
                setFromDate(e.target.value);
                setPage(1);
              }}
              style={{ width: 150 }}
              aria-label="From date"
            />
            <Input
              type="date"
              value={toDate}
              onChange={(e) => {
                setToDate(e.target.value);
                setPage(1);
              }}
              style={{ width: 150 }}
              aria-label="To date"
            />
            <Input
              allowClear
              placeholder="Entity ID (e.g. 12)"
              value={entityId}
              onChange={(e) => {
                setEntityId(e.target.value);
                setPage(1);
              }}
              style={{ width: 170 }}
            />
            {(entityName || userIdText || fromDate || toDate || entityId) && (
              <Button onClick={resetFilters}>Clear filters</Button>
            )}
          </>
        }
        data={data}
        columns={columns}
        rowKey="id"
        isLoading={isLoading}
        isError={isError}
        error={error}
        onRetry={refetch}
        page={page}
        pageSize={pageSize}
        onPageChange={(nextPage, nextSize) => {
          setPage(nextPage);
          setPageSize(nextSize);
        }}
        emptyTitle="No audit entries for this filter"
        emptyDescription="Widen the date range or clear the entity / entity ID filters."
      />

      <Modal
        open={selectedLog !== null}
        title={
          selectedLog
            ? `Audit Diff · ${selectedLog.entityName} #${selectedLog.entityId}`
            : 'Audit Diff'
        }
        footer={
          <Button type="primary" onClick={() => setSelectedLog(null)}>
            Close
          </Button>
        }
        onCancel={() => setSelectedLog(null)}
        width={680}
      >
        {selectedLog && (
          <div style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
            <div style={{ fontSize: 13, color: '#475569' }}>
              <StatusTag status={selectedLog.action} /> ·{' '}
              <span className="tabular-nums">{formatVnDateTime(selectedLog.timestamp)}</span> ·{' '}
              {selectedLog.userFullName ?? 'System'} ({selectedLog.ipAddress ?? '—'})
            </div>
            <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 12 }}>
              <div>
                <div style={{ fontSize: 12, fontWeight: 600, color: '#64748B', marginBottom: 4 }}>
                  OldValues (JSON)
                </div>
                <pre
                  style={{
                    background: '#FEF2F2',
                    border: '1px solid #FECACA',
                    borderRadius: 6,
                    padding: 10,
                    fontSize: 12,
                    overflow: 'auto',
                    maxHeight: 320,
                    margin: 0,
                  }}
                >
                  {prettyJson(selectedLog.oldValues)}
                </pre>
              </div>
              <div>
                <div style={{ fontSize: 12, fontWeight: 600, color: '#64748B', marginBottom: 4 }}>
                  NewValues (JSON)
                </div>
                <pre
                  style={{
                    background: '#ECFDF5',
                    border: '1px solid #A7F3D0',
                    borderRadius: 6,
                    padding: 10,
                    fontSize: 12,
                    overflow: 'auto',
                    maxHeight: 320,
                    margin: 0,
                  }}
                >
                  {prettyJson(selectedLog.newValues)}
                </pre>
              </div>
            </div>
          </div>
        )}
      </Modal>
    </>
  );
};
