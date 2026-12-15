import React, { useMemo, useState } from 'react';
import { PlusOutlined, SearchOutlined } from '@ant-design/icons';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Button, Card, Col, Input, message, Row, Select, Space, Table, Tabs } from 'antd';
import type { TableProps } from 'antd';
import { parseApiError } from '../../api/client';
import { useAuth } from '../../auth/AuthContext';
import { ROLES } from '../../auth/roles';
import {
  EmptyState,
  ErrorState,
  LoadingState,
  StatusTag,
} from '../../components/common';
import { PageHeader } from '../../layouts/PageHeader';
import { CreateRepairModal } from './CreateRepairModal';
import { RepairDetailDrawer } from './RepairDetailDrawer';
import { serviceApi, type RepairListItemDto, type RepairStatus } from './serviceApi';
import { formatRelativeAge, formatVnDateTime } from './utils';

const KANBAN_DOT_COLOR: Record<string, string> = {
  Submitted: '#2563EB',
  Assigned: '#0284C7',
  InProgress: '#7C3AED',
  Completed: '#059669',
};

export const RepairsPage: React.FC = () => {
  const { user } = useAuth();
  const queryClient = useQueryClient();

  const isAdmin = user?.role === ROLES.DormitoryAdmin;
  const isStaff = user?.role === ROLES.MaintenanceStaff;
  const isResident = user?.role === ROLES.Resident;

  const [activeTab, setActiveTab] = useState<'open' | 'closed'>('open');
  const [search, setSearch] = useState('');
  const [buildingId, setBuildingId] = useState<number | undefined>(undefined);
  const [selectedRepairId, setSelectedRepairId] = useState<number | null>(null);
  const [createOpen, setCreateOpen] = useState(false);

  const {
    data,
    isLoading,
    isError,
    error,
    refetch,
  } = useQuery({
    queryKey: ['repairs', { search, buildingId, role: user?.role }],
    queryFn: () =>
      serviceApi.listRepairs({
        search: search.trim() || undefined,
        buildingId,
        page: 1,
        pageSize: 100,
      }),
  });

  const quickStartMutation = useMutation({
    mutationFn: (id: number) => serviceApi.changeRepairStatus(id, { action: 'Start' }),
    onSuccess: () => {
      message.success('Started work on the repair request.');
      queryClient.invalidateQueries({ queryKey: ['repairs'] });
      queryClient.invalidateQueries({ queryKey: ['sidebar-open-repairs'] });
    },
    onError: (err) => message.error(parseApiError(err).message),
  });

  const allItems = data?.items ?? [];

  const buildingOptions = useMemo(() => {
    const map = new Map<number, string>();
    allItems.forEach((item) => map.set(item.buildingId, `Building ${item.buildingCode}`));
    return Array.from(map.entries()).map(([id, label]) => ({ value: id, label }));
  }, [allItems]);

  const openItems = useMemo(
    () => allItems.filter((r) => ['Submitted', 'Assigned', 'InProgress'].includes(r.status)),
    [allItems],
  );

  const closedItems = useMemo(
    () => allItems.filter((r) => ['Completed', 'Rejected', 'Cancelled'].includes(r.status)),
    [allItems],
  );

  const tableColumns: TableProps<RepairListItemDto>['columns'] = [
    {
      title: 'REQUEST',
      dataIndex: 'requestNo',
      key: 'requestNo',
      render: (val: string) => (
        <span className="tabular-nums" style={{ fontWeight: 600, color: '#1E3A8A' }}>
          {val}
        </span>
      ),
    },
    {
      title: 'ROOM',
      dataIndex: 'roomNumber',
      key: 'roomNumber',
      render: (room: string, r) => (
        <span className="tabular-nums">
          {room} ({r.buildingCode})
        </span>
      ),
    },
    {
      title: 'TITLE',
      dataIndex: 'title',
      key: 'title',
      ellipsis: true,
      render: (val: string) => <span style={{ fontWeight: 500 }}>{val}</span>,
    },
    {
      title: 'STATUS',
      dataIndex: 'status',
      key: 'status',
      render: (status: string) => <StatusTag status={status} />,
    },
    {
      title: 'ASSIGNED TO',
      dataIndex: 'assignedStaffName',
      key: 'assignedStaffName',
      render: (name: string | null, r) =>
        name ? `${name}${r.assignedStaffCode ? ` (${r.assignedStaffCode})` : ''}` : '—',
    },
    {
      title: 'CREATED',
      dataIndex: 'createdAt',
      key: 'createdAt',
      render: (val: string) => (
        <span className="tabular-nums" style={{ fontSize: 12, color: '#64748B' }}>
          {formatVnDateTime(val)}
        </span>
      ),
    },
  ];

  const renderKanbanColumn = (status: RepairStatus, label: string, items: RepairListItemDto[]) => (
    <Col xs={24} md={8} key={status}>
      <div
        style={{
          background: '#F1F5F9',
          border: '1px solid #E2E8F0',
          borderRadius: 8,
          padding: 12,
          minHeight: 360,
        }}
      >
        <div
          style={{
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'space-between',
            marginBottom: 12,
          }}
        >
          <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
            <span
              style={{
                width: 8,
                height: 8,
                borderRadius: '50%',
                background: KANBAN_DOT_COLOR[status] ?? '#64748B',
              }}
            />
            <span style={{ fontWeight: 600, fontSize: 13, color: '#0F172A' }}>{label}</span>
          </div>
          <span
            className="tabular-nums"
            style={{
              fontSize: 12,
              fontWeight: 600,
              color: '#475569',
              background: '#FFFFFF',
              border: '1px solid #E2E8F0',
              borderRadius: 999,
              padding: '1px 8px',
            }}
          >
            {items.length}
          </span>
        </div>

        <div style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
          {items.length === 0 ? (
            <div style={{ textAlign: 'center', color: '#94A3B8', fontSize: 12, padding: '24px 0' }}>
              No requests
            </div>
          ) : (
            items.map((item) => (
              <Card
                key={item.id}
                size="small"
                hoverable
                onClick={() => setSelectedRepairId(item.id)}
                style={{ borderColor: '#E2E8F0', borderRadius: 6 }}
              >
                <div
                  style={{
                    display: 'flex',
                    justifyContent: 'space-between',
                    alignItems: 'center',
                    marginBottom: 6,
                  }}
                >
                  <span className="tabular-nums" style={{ fontSize: 12, fontWeight: 600, color: '#2563EB' }}>
                    {item.requestNo}
                  </span>
                  <span className="tabular-nums" style={{ fontSize: 11, color: '#64748B' }}>
                    {formatRelativeAge(item.createdAt)}
                  </span>
                </div>
                <div
                  style={{
                    fontWeight: 600,
                    fontSize: 13,
                    color: '#0F172A',
                    marginBottom: 6,
                    overflowWrap: 'anywhere',
                  }}
                >
                  {item.title}
                </div>
                <div
                  style={{
                    display: 'flex',
                    justifyContent: 'space-between',
                    alignItems: 'center',
                    gap: 8,
                    fontSize: 12,
                    color: '#64748B',
                  }}
                >
                  <span className="tabular-nums" style={{ flexShrink: 0 }}>
                    Room {item.roomNumber} · {item.buildingCode}
                  </span>
                  <span
                    style={{
                      overflow: 'hidden',
                      textOverflow: 'ellipsis',
                      whiteSpace: 'nowrap',
                      minWidth: 0,
                    }}
                  >
                    {item.assignedStaffName ?? item.residentName ?? '—'}
                  </span>
                </div>

                {isStaff && item.status === 'Assigned' && (
                  <div style={{ marginTop: 10 }}>
                    <Button
                      size="small"
                      type="primary"
                      loading={quickStartMutation.isPending}
                      onClick={(e) => {
                        e.stopPropagation();
                        quickStartMutation.mutate(item.id);
                      }}
                    >
                      Start work
                    </Button>
                  </div>
                )}
                {isStaff && item.status === 'InProgress' && (
                  <div style={{ marginTop: 10 }}>
                    <Button
                      size="small"
                      type="primary"
                      onClick={(e) => {
                        e.stopPropagation();
                        setSelectedRepairId(item.id);
                      }}
                    >
                      Complete...
                    </Button>
                  </div>
                )}
              </Card>
            ))
          )}
        </div>
      </div>
    </Col>
  );

  const headerConfig = isResident
    ? {
        eyebrow: 'MY ACCOUNT',
        title: 'My repair requests',
        subtitle: 'Submit repair requests for your room and track progress.',
        actions: (
          <Button type="primary" icon={<PlusOutlined />} onClick={() => setCreateOpen(true)}>
            Report a problem
          </Button>
        ),
      }
    : isStaff
      ? {
          eyebrow: 'MY WORK',
          title: 'My repair jobs',
          subtitle: 'Maintenance jobs currently assigned to you.',
        }
      : {
          eyebrow: 'OPERATIONS',
          title: 'Repair requests',
          subtitle: 'Review requests, assign maintenance staff, and track status history.',
          actions: isAdmin ? (
            <Button type="primary" icon={<PlusOutlined />} onClick={() => setCreateOpen(true)}>
              New request
            </Button>
          ) : undefined,
        };

  return (
    <div>
      <PageHeader {...headerConfig} />

      {/* Filter Bar */}
      <Space wrap style={{ marginBottom: 16 }}>
        <Input
          allowClear
          prefix={<SearchOutlined style={{ color: '#94A3B8' }} />}
          placeholder="Request no., room or title"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
          style={{ width: 260 }}
        />
        {!isResident && (
          <Select
            allowClear
            placeholder="All buildings"
            value={buildingId}
            onChange={(val) => setBuildingId(val)}
            options={buildingOptions}
            style={{ width: 180 }}
          />
        )}
      </Space>

      {isLoading ? (
        <LoadingState rows={6} />
      ) : isError ? (
        <ErrorState error={error} onRetry={refetch} />
      ) : isResident ? (
        allItems.length === 0 ? (
          <EmptyState
            title="No repair requests yet"
            description="Click 'Report a problem' to submit a repair request for your room."
          />
        ) : (
          <Card styles={{ body: { padding: 0 } }} style={{ borderColor: '#E2E8F0' }}>
            <Table<RepairListItemDto>
              rowKey="id"
              columns={tableColumns}
              dataSource={allItems}
              size="middle"
              scroll={{ x: 'max-content' }}
              pagination={{ pageSize: 10 }}
              onRow={(record) => ({
                onClick: () => setSelectedRepairId(record.id),
                style: { cursor: 'pointer' },
              })}
            />
          </Card>
        )
      ) : (
        <Tabs
          activeKey={activeTab}
          onChange={(k) => setActiveTab(k as 'open' | 'closed')}
          items={[
            {
              key: 'open',
              label: isStaff ? `My jobs (${openItems.length})` : `Open (${openItems.length})`,
              children: isStaff ? (
                <Row gutter={[16, 16]}>
                  {renderKanbanColumn(
                    'Assigned',
                    'Assigned',
                    allItems.filter((x) => x.status === 'Assigned'),
                  )}
                  {renderKanbanColumn(
                    'InProgress',
                    'In progress',
                    allItems.filter((x) => x.status === 'InProgress'),
                  )}
                  {renderKanbanColumn(
                    'Completed',
                    'Completed',
                    allItems.filter((x) => x.status === 'Completed'),
                  )}
                </Row>
              ) : (
                <Row gutter={[16, 16]}>
                  {renderKanbanColumn(
                    'Submitted',
                    'Submitted',
                    openItems.filter((x) => x.status === 'Submitted'),
                  )}
                  {renderKanbanColumn(
                    'Assigned',
                    'Assigned',
                    openItems.filter((x) => x.status === 'Assigned'),
                  )}
                  {renderKanbanColumn(
                    'InProgress',
                    'In progress',
                    openItems.filter((x) => x.status === 'InProgress'),
                  )}
                </Row>
              ),
            },
            {
              key: 'closed',
              label: `Closed (${closedItems.length})`,
              children:
                closedItems.length === 0 ? (
                  <EmptyState
                    title="No closed requests yet"
                    description="Completed, rejected, or cancelled requests will appear here."
                  />
                ) : (
                  <Card styles={{ body: { padding: 0 } }} style={{ borderColor: '#E2E8F0' }}>
                    <Table<RepairListItemDto>
                      rowKey="id"
                      columns={tableColumns}
                      dataSource={closedItems}
                      size="middle"
                      scroll={{ x: 'max-content' }}
                      pagination={{ pageSize: 10 }}
                      onRow={(record) => ({
                        onClick: () => setSelectedRepairId(record.id),
                        style: { cursor: 'pointer' },
                      })}
                    />
                  </Card>
                ),
            },
          ]}
        />
      )}

      <RepairDetailDrawer
        repairId={selectedRepairId}
        onClose={() => setSelectedRepairId(null)}
      />

      <CreateRepairModal
        open={createOpen}
        isResident={isResident}
        onClose={() => setCreateOpen(false)}
      />
    </div>
  );
};
