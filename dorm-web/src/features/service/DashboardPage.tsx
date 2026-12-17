import React, { useMemo, useState } from 'react';
import {
  ArrowRightOutlined,
  DownloadOutlined,
  WarningOutlined,
} from '@ant-design/icons';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { Button, Card, Col, Empty, Input, Row, Select, Space, Table } from 'antd';
import type { TableProps } from 'antd';
import { useNavigate } from 'react-router-dom';
import {
  Bar,
  BarChart,
  CartesianGrid,
  Cell,
  Legend,
  Line,
  LineChart,
  Pie,
  PieChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import { useAuth } from '../../auth/AuthContext';
import { REPAIR_ROLES, ROLES } from '../../auth/roles';
import {
  EmptyState,
  ErrorState,
  LoadingState,
  MoneyText,
  StatusTag,
} from '../../components/common';
import { PageHeader } from '../../layouts/PageHeader';
import { billingApi, type Invoice } from '../billing/api';
import {
  serviceApi,
  type AbnormalUsageDto,
  type BuildingSummaryRowDto,
} from './serviceApi';
import { exportToCsv } from './utils';

const REPAIR_PIE_COLORS: Record<string, string> = {
  Submitted: '#2563EB',
  Assigned: '#0EA5E9',
  InProgress: '#7C3AED',
  Completed: '#10B981',
  Rejected: '#EF4444',
  Cancelled: '#94A3B8',
};

// Same roles as the /invoices route in App.tsx
const INVOICE_ROLES: string[] = [ROLES.DormitoryAdmin, ROLES.Manager, ROLES.FinanceOfficer];

// Current month in Asia/Ho_Chi_Minh, so repairs created this month appear in the charts.
function currentMonth(): string {
  return new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Ho_Chi_Minh', year: 'numeric', month: '2-digit' })
    .format(new Date());
}

function defaultMonthRange(): { from: string; to: string } {
  const to = currentMonth();
  const [toY, toM] = to.split('-').map(Number);
  const fromDate = new Date(Date.UTC(toY, toM - 6, 1));
  const pad = (n: number) => String(n).padStart(2, '0');
  return {
    from: `${fromDate.getUTCFullYear()}-${pad(fromDate.getUTCMonth() + 1)}`,
    to,
  };
}

export const DashboardPage: React.FC = () => {
  const navigate = useNavigate();
  const { user } = useAuth();
  const canOpenInvoices = !!user && INVOICE_ROLES.includes(user.role);
  const canOpenRepairs = !!user && REPAIR_ROLES.includes(user.role);
  const defaults = useMemo(() => defaultMonthRange(), []);

  const [fromMonth, setFromMonth] = useState(defaults.from);
  const [toMonth, setToMonth] = useState(defaults.to);
  const [buildingId, setBuildingId] = useState<number | undefined>(undefined);
  const [utilityType, setUtilityType] = useState<string | undefined>(undefined);

  const queryParams = useMemo(
    () => ({
      from: fromMonth || undefined,
      to: toMonth || undefined,
      buildingId,
    }),
    [fromMonth, toMonth, buildingId],
  );

  const summaryQuery = useQuery({
    queryKey: ['dashboard-summary', queryParams],
    queryFn: () => serviceApi.getDashboardSummary(queryParams),
  });

  const byBuildingQuery = useQuery({
    queryKey: ['dashboard-by-building', queryParams],
    queryFn: () => serviceApi.getDashboardByBuilding(queryParams),
  });

  const buildingOptionsQuery = useQuery({
    queryKey: ['dashboard-by-building', { from: queryParams.from, to: queryParams.to }],
    queryFn: () => serviceApi.getDashboardByBuilding({ from: queryParams.from, to: queryParams.to }),
  });

  const monthlyQuery = useQuery({
    queryKey: ['dashboard-monthly', queryParams],
    queryFn: () => serviceApi.getDashboardMonthly(queryParams),
  });

  const abnormalQuery = useQuery({
    queryKey: ['dashboard-abnormal-usage', queryParams, utilityType],
    queryFn: () => serviceApi.getDashboardAbnormalUsage({ ...queryParams, utilityType }),
    placeholderData: keepPreviousData,
  });

  const overdueInvoicesQuery = useQuery({
    queryKey: ['dashboard-overdue-invoices', { buildingId }],
    queryFn: () => billingApi.invoices({ overdue: true, buildingId, pageSize: 5 }),
    enabled: canOpenInvoices,
  });

  const isLoading =
    summaryQuery.isLoading ||
    byBuildingQuery.isLoading ||
    monthlyQuery.isLoading ||
    abnormalQuery.isLoading;

  const firstError =
    summaryQuery.error ||
    byBuildingQuery.error ||
    monthlyQuery.error ||
    abnormalQuery.error;

  const refetchAll = () => {
    summaryQuery.refetch();
    byBuildingQuery.refetch();
    monthlyQuery.refetch();
    abnormalQuery.refetch();
  };

  const summary = summaryQuery.data;
  const byBuilding = byBuildingQuery.data;
  const monthly = monthlyQuery.data ?? [];
  const abnormal = abnormalQuery.data ?? [];

  const repairPieData = useMemo(() => {
    if (!summary) return [];
    const r = summary.repairs;
    return [
      { name: 'Submitted', value: r.submitted },
      { name: 'Assigned', value: r.assigned },
      { name: 'InProgress', value: r.inProgress },
      { name: 'Completed', value: r.completed },
      { name: 'Rejected', value: r.rejected },
      { name: 'Cancelled', value: r.cancelled },
    ].filter((d) => d.value > 0);
  }, [summary]);

  const handleExportCsv = () => {
    if (!byBuilding) return;
    const headers = [
      'Building Code',
      'Building Name',
      'Total Rooms',
      'Total Beds',
      'Usable Beds',
      'Occupied Beds',
      'Occupancy Rate (%)',
      'Electricity (kWh)',
      'Water (m3)',
      'Billed Amount (VND)',
      'Revenue (VND)',
      'Outstanding (VND)',
      'Open Repairs',
      'Completed Repairs',
    ];

    const allRows = [...byBuilding.items, byBuilding.total].map((row) => [
      row.buildingCode,
      row.buildingName,
      row.totalRooms,
      row.totalBeds,
      row.usableBeds,
      row.occupiedBeds,
      row.occupancyRate ?? 'N/A',
      row.electricityKwh,
      row.waterM3,
      row.billedAmount,
      row.revenue,
      row.outstandingAmount,
      row.openRepairs,
      row.completedRepairs,
    ]);

    exportToCsv(`dashboard-summary-${fromMonth}-to-${toMonth}.csv`, headers, allRows);
  };

  const buildingColumns: TableProps<BuildingSummaryRowDto>['columns'] = [
    {
      title: 'BUILDING',
      key: 'building',
      render: (_, r) => (
        <span style={{ fontWeight: 600, color: '#0F172A' }}>
          {r.buildingCode} · {r.buildingName}
        </span>
      ),
    },
    {
      title: 'ROOMS',
      dataIndex: 'totalRooms',
      align: 'right',
      render: (v: number) => <span className="tabular-nums">{v}</span>,
    },
    {
      title: 'BEDS',
      dataIndex: 'totalBeds',
      align: 'right',
      render: (v: number) => <span className="tabular-nums">{v}</span>,
    },
    {
      title: 'USABLE',
      dataIndex: 'usableBeds',
      align: 'right',
      render: (v: number) => <span className="tabular-nums">{v}</span>,
    },
    {
      title: 'OCCUPIED',
      dataIndex: 'occupiedBeds',
      align: 'right',
      render: (v: number) => <span className="tabular-nums">{v}</span>,
    },
    {
      title: 'OCCUPANCY',
      dataIndex: 'occupancyRate',
      align: 'right',
      render: (v: number | null) => (
        <span className="tabular-nums" style={{ fontWeight: 600 }}>
          {v === null ? 'N/A' : `${v.toFixed(1)}%`}
        </span>
      ),
    },
    {
      title: 'KWH / M³',
      key: 'consumption',
      align: 'right',
      render: (_, r) => (
        <span className="tabular-nums">
          {r.electricityKwh} / {r.waterM3}
        </span>
      ),
    },
    {
      title: 'REVENUE',
      dataIndex: 'revenue',
      align: 'right',
      render: (v: number) => <MoneyText amount={v} compact />,
    },
    {
      title: 'OUTSTANDING',
      dataIndex: 'outstandingAmount',
      align: 'right',
      render: (v: number) => <MoneyText amount={v} compact />,
    },
    {
      title: 'OPEN REPAIRS (NOW)',
      dataIndex: 'openRepairs',
      align: 'right',
      render: (v: number) => (
        <span className="tabular-nums" style={{ fontWeight: 600, color: v > 0 ? '#2563EB' : '#64748B' }}>
          {v}
        </span>
      ),
    },
  ];

  const abnormalColumns: TableProps<AbnormalUsageDto>['columns'] = [
    {
      title: 'ROOM',
      key: 'room',
      render: (_, r) => (
        <span className="tabular-nums" style={{ fontWeight: 600 }}>
          {r.roomNumber} ({r.buildingCode})
        </span>
      ),
    },
    { title: 'UTILITY', dataIndex: 'utilityType' },
    {
      title: 'USAGE',
      dataIndex: 'consumption',
      align: 'right',
      render: (v: number) => <span className="tabular-nums">{v}</span>,
    },
    {
      title: '3-MONTH AVG',
      dataIndex: 'threeMonthAverage',
      align: 'right',
      render: (v: number) => <span className="tabular-nums">{v}</span>,
    },
    {
      title: 'FLAG',
      dataIndex: 'flag',
      render: (flag: string) => <StatusTag status={flag} />,
    },
  ];

  const overdueColumns: TableProps<Invoice>['columns'] = [
    {
      title: 'ROOM',
      key: 'room',
      render: (_, r) => (
        <span className="tabular-nums" style={{ fontWeight: 600 }}>
          {r.roomNumber} ({r.buildingCode})
        </span>
      ),
    },
    {
      title: 'MONTH',
      dataIndex: 'month',
      render: (v: string) => <span className="tabular-nums">{v}</span>,
    },
    {
      title: 'BALANCE',
      dataIndex: 'balance',
      align: 'right',
      render: (v: number) => <MoneyText amount={v} compact />,
    },
    {
      title: 'DUE DATE',
      dataIndex: 'dueDate',
      align: 'right',
      render: (v: string) => <span className="tabular-nums">{v}</span>,
    },
  ];

  return (
    <div>
      <PageHeader
        eyebrow={`OVERVIEW · ${fromMonth} → ${toMonth}`}
        title="Dashboard"
        subtitle="Overview of dormitory occupancy, utility usage, billing, and maintenance requests."
        actions={
          <Button
            icon={<DownloadOutlined />}
            onClick={handleExportCsv}
            disabled={!byBuilding}
          >
            Export CSV
          </Button>
        }
      />

      {/* Filter Bar */}
      <Space wrap style={{ marginBottom: 20 }}>
        <Input
          type="month"
          value={fromMonth}
          onChange={(e) => {
            const value = e.target.value;
            setFromMonth(value);
            if (value && toMonth && value > toMonth) setToMonth(value);
          }}
          style={{ width: 155 }}
          aria-label="From month"
        />
        <Input
          type="month"
          value={toMonth}
          onChange={(e) => {
            const value = e.target.value;
            setToMonth(value);
            if (value && fromMonth && value < fromMonth) setFromMonth(value);
          }}
          style={{ width: 155 }}
          aria-label="To month"
        />
        <Select
          allowClear
          placeholder="All buildings"
          value={buildingId}
          onChange={(v) => setBuildingId(v)}
          style={{ width: 180 }}
          options={(buildingOptionsQuery.data?.items ?? [])
            .filter((b) => b.buildingId !== null)
            .map((b) => ({
              value: b.buildingId!,
              label: `${b.buildingCode} · ${b.buildingName}`,
            }))}
        />
      </Space>

      {isLoading ? (
        <LoadingState kpiCount={5} rows={6} />
      ) : firstError ? (
        <ErrorState error={firstError} onRetry={refetchAll} />
      ) : summary ? (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 20 }}>
          {/* 5 KPI Strip */}
          <Row gutter={[12, 12]}>
            <Col xs={24} sm={12} lg={5} style={{ flex: '1 1 180px' }}>
              <Card size="small" style={{ borderColor: '#E2E8F0', height: '100%' }}>
                <div style={{ fontSize: 11, fontWeight: 600, color: '#64748B', letterSpacing: '0.05em' }}>
                  OCCUPANCY RATE
                </div>
                <div className="tabular-nums" style={{ fontSize: 26, fontWeight: 700, color: '#0F172A', margin: '4px 0' }}>
                  {summary.occupancyRate === null ? 'N/A' : `${summary.occupancyRate.toFixed(1)}%`}
                </div>
                <div style={{ fontSize: 12, color: '#64748B' }}>
                  {summary.beds.occupiedBeds} of {summary.beds.usableBeds} usable beds ·{' '}
                  {summary.beds.maintenanceBeds} maintenance · as of {summary.referenceDate}
                </div>
              </Card>
            </Col>

            <Col xs={24} sm={12} lg={5} style={{ flex: '1 1 180px' }}>
              <Card size="small" style={{ borderColor: '#E2E8F0', height: '100%' }}>
                <div style={{ fontSize: 11, fontWeight: 600, color: '#64748B', letterSpacing: '0.05em' }}>
                  REVENUE
                </div>
                <div style={{ fontSize: 26, fontWeight: 700, color: '#0F172A', margin: '4px 0' }}>
                  <MoneyText amount={summary.revenue} compact />
                </div>
                <div style={{ fontSize: 12, color: '#64748B' }}>
                  Collected in period · Outstanding on its invoices:{' '}
                  <MoneyText amount={summary.outstandingCharges} compact />
                </div>
              </Card>
            </Col>

            <Col xs={24} sm={12} lg={5} style={{ flex: '1 1 180px' }}>
              <Card
                size="small"
                hoverable={canOpenInvoices}
                onClick={canOpenInvoices ? () => navigate('/invoices?overdue=true') : undefined}
                style={{ borderColor: '#E2E8F0', height: '100%' }}
              >
                <div style={{ fontSize: 11, fontWeight: 600, color: '#B45309', letterSpacing: '0.05em' }}>
                  <WarningOutlined style={{ marginRight: 4 }} />
                  OVERDUE PAYMENTS
                </div>
                <div style={{ fontSize: 26, fontWeight: 700, color: '#0F172A', margin: '4px 0' }}>
                  <MoneyText amount={summary.overdueAmount} compact />
                </div>
                <div style={{ fontSize: 12, color: '#64748B' }}>
                  {summary.overdueInvoiceCount} invoices past due today, all months
                  {canOpenInvoices && (
                    <span style={{ color: '#2563EB', fontWeight: 600 }}>
                      {' '}
                      · Invoices <ArrowRightOutlined />
                    </span>
                  )}
                </div>
              </Card>
            </Col>

            <Col xs={24} sm={12} lg={5} style={{ flex: '1 1 180px' }}>
              <Card size="small" style={{ borderColor: '#E2E8F0', height: '100%' }}>
                <div style={{ fontSize: 11, fontWeight: 600, color: '#64748B', letterSpacing: '0.05em' }}>
                  CONSUMPTION
                </div>
                <div className="tabular-nums" style={{ fontSize: 22, fontWeight: 700, color: '#0F172A', margin: '6px 0' }}>
                  {summary.electricityKwh} kWh
                </div>
                <div className="tabular-nums" style={{ fontSize: 12, color: '#64748B' }}>
                  Water: {summary.waterM3} m³ · in period
                </div>
              </Card>
            </Col>

            <Col xs={24} sm={12} lg={5} style={{ flex: '1 1 180px' }}>
              <Card
                size="small"
                hoverable={canOpenRepairs}
                onClick={canOpenRepairs ? () => navigate('/repairs') : undefined}
                style={{ borderColor: '#E2E8F0', height: '100%' }}
              >
                <div style={{ fontSize: 11, fontWeight: 600, color: '#64748B', letterSpacing: '0.05em' }}>
                  OPEN REPAIRS (NOW)
                </div>
                <div className="tabular-nums" style={{ fontSize: 26, fontWeight: 700, color: '#2563EB', margin: '4px 0' }}>
                  {summary.repairs.openRepairs}
                </div>
                <div style={{ fontSize: 12, color: '#64748B', display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                  <span>
                    {summary.repairs.submitted} sub · {summary.repairs.assigned} asg · {summary.repairs.inProgress} wip
                  </span>
                  {canOpenRepairs && (
                    <span style={{ color: '#2563EB', fontWeight: 600 }}>
                      Board <ArrowRightOutlined />
                    </span>
                  )}
                </div>
              </Card>
            </Col>
          </Row>

          {/* 3 Recharts Charts */}
          <Row gutter={[16, 16]}>
            <Col xs={24} lg={8}>
              <Card
                title="Capacity & repairs by building"
                size="small"
                style={{ borderColor: '#E2E8F0', height: '100%' }}
              >
                <div style={{ width: '100%', height: 240 }}>
                  <ResponsiveContainer width="100%" height="100%">
                    <BarChart data={byBuilding?.items ?? []}>
                      <CartesianGrid strokeDasharray="3 3" stroke="#E2E8F0" />
                      <XAxis dataKey="buildingCode" fontSize={12} />
                      <YAxis fontSize={12} />
                      <Tooltip />
                      <Legend wrapperStyle={{ fontSize: 12 }} />
                      <Bar dataKey="usableBeds" name="Usable beds" fill="#94A3B8" radius={[4, 4, 0, 0]} />
                      <Bar dataKey="occupiedBeds" name="Occupied" fill="#2563EB" radius={[4, 4, 0, 0]} />
                      <Bar dataKey="openRepairs" name="Open repairs" fill="#0D9488" radius={[4, 4, 0, 0]} />
                    </BarChart>
                  </ResponsiveContainer>
                </div>
              </Card>
            </Col>

            <Col xs={24} lg={8}>
              <Card
                title="Monthly trend"
                size="small"
                style={{ borderColor: '#E2E8F0', height: '100%' }}
              >
                <div style={{ width: '100%', height: 240 }}>
                  <ResponsiveContainer width="100%" height="100%">
                    <LineChart data={monthly}>
                      <CartesianGrid strokeDasharray="3 3" stroke="#E2E8F0" />
                      <XAxis dataKey="month" fontSize={12} />
                      <YAxis fontSize={12} allowDecimals={false} />
                      <Tooltip />
                      <Legend wrapperStyle={{ fontSize: 12 }} />
                      <Line
                        type="monotone"
                        dataKey="newRepairs"
                        name="New repairs"
                        stroke="#D97706"
                        strokeWidth={2}
                      />
                      <Line
                        type="monotone"
                        dataKey="completedRepairs"
                        name="Completed"
                        stroke="#2563EB"
                        strokeWidth={2}
                        strokeDasharray="5 5"
                      />
                    </LineChart>
                  </ResponsiveContainer>
                </div>
              </Card>
            </Col>

            <Col xs={24} lg={8}>
              <Card
                title="Repair status distribution"
                // Đơn mở đếm tại thời điểm hiện tại, đơn đã đóng đếm theo kỳ (issue #41, review PR #45 điểm 1)
                extra={<span style={{ fontSize: 12, color: '#64748B' }}>Open: now · Closed: in period</span>}
                size="small"
                style={{ borderColor: '#E2E8F0', height: '100%' }}
              >
                <div style={{ width: '100%', height: 240 }}>
                  {repairPieData.length === 0 ? (
                    <div
                      style={{
                        height: '100%',
                        display: 'flex',
                        alignItems: 'center',
                        justifyContent: 'center',
                        padding: '0 12px',
                      }}
                    >
                      <Empty
                        image={Empty.PRESENTED_IMAGE_SIMPLE}
                        description={
                          <div>
                            <div style={{ fontWeight: 600, fontSize: 14, color: '#0F172A', marginBottom: 2 }}>
                              No repair requests
                            </div>
                            <div style={{ fontSize: 12, color: '#64748B' }}>
                              No requests found in the selected date range.
                            </div>
                          </div>
                        }
                      />
                    </div>
                  ) : (
                    <ResponsiveContainer width="100%" height="100%">
                      <PieChart>
                        <Pie
                          data={repairPieData}
                          dataKey="value"
                          nameKey="name"
                          cx="50%"
                          cy="50%"
                          innerRadius={52}
                          outerRadius={82}
                          paddingAngle={2}
                        >
                          {repairPieData.map((entry) => (
                            <Cell
                              key={entry.name}
                              fill={REPAIR_PIE_COLORS[entry.name] ?? '#64748B'}
                            />
                          ))}
                        </Pie>
                        <Tooltip />
                        <Legend wrapperStyle={{ fontSize: 12 }} />
                      </PieChart>
                    </ResponsiveContainer>
                  )}
                </div>
              </Card>
            </Col>
          </Row>

          {/* Table 1: Summary by building (with Total row & drill-down) */}
          <Card
            title="Summary by building"
            extra={<span style={{ fontSize: 12, color: '#64748B' }}>Select a row to open building</span>}
            styles={{ body: { padding: 0 } }}
            style={{ borderColor: '#E2E8F0' }}
          >
            <Table<BuildingSummaryRowDto>
              rowKey={(r) => r.buildingCode}
              columns={buildingColumns}
              dataSource={byBuilding?.items ?? []}
              pagination={false}
              size="middle"
              scroll={{ x: 'max-content' }}
              onRow={(record) => ({
                onClick: () =>
                  record.buildingId && navigate(`/buildings?buildingId=${record.buildingId}`),
                style: { cursor: record.buildingId ? 'pointer' : 'default' },
              })}
              summary={() =>
                byBuilding?.total ? (
                  <Table.Summary.Row style={{ background: '#F8FAFC', fontWeight: 700 }}>
                    <Table.Summary.Cell index={0}>Total</Table.Summary.Cell>
                    <Table.Summary.Cell index={1} align="right">
                      <span className="tabular-nums">{byBuilding.total.totalRooms}</span>
                    </Table.Summary.Cell>
                    <Table.Summary.Cell index={2} align="right">
                      <span className="tabular-nums">{byBuilding.total.totalBeds}</span>
                    </Table.Summary.Cell>
                    <Table.Summary.Cell index={3} align="right">
                      <span className="tabular-nums">{byBuilding.total.usableBeds}</span>
                    </Table.Summary.Cell>
                    <Table.Summary.Cell index={4} align="right">
                      <span className="tabular-nums">{byBuilding.total.occupiedBeds}</span>
                    </Table.Summary.Cell>
                    <Table.Summary.Cell index={5} align="right">
                      <span className="tabular-nums">
                        {byBuilding.total.occupancyRate === null
                          ? 'N/A'
                          : `${byBuilding.total.occupancyRate.toFixed(1)}%`}
                      </span>
                    </Table.Summary.Cell>
                    <Table.Summary.Cell index={6} align="right">
                      <span className="tabular-nums">
                        {byBuilding.total.electricityKwh} / {byBuilding.total.waterM3}
                      </span>
                    </Table.Summary.Cell>
                    <Table.Summary.Cell index={7} align="right">
                      <MoneyText amount={byBuilding.total.revenue} compact />
                    </Table.Summary.Cell>
                    <Table.Summary.Cell index={8} align="right">
                      <MoneyText amount={byBuilding.total.outstandingAmount} compact />
                    </Table.Summary.Cell>
                    <Table.Summary.Cell index={9} align="right">
                      <span className="tabular-nums">{byBuilding.total.openRepairs}</span>
                    </Table.Summary.Cell>
                  </Table.Summary.Row>
                ) : null
              }
            />
          </Card>

          {/* Table 2 & 3: Abnormal usage + Overdue invoices */}
          <Row gutter={[16, 16]}>
            <Col xs={24} lg={12}>
              <Card
                title="Abnormal usage"
                size="small"
                extra={
                  <Space size={8}>
                    <span style={{ fontSize: 12, color: '#64748B' }}>Month {toMonth}</span>
                    <Select
                      allowClear
                      size="small"
                      placeholder="All utilities"
                      aria-label="Utility for abnormal usage"
                      value={utilityType}
                      onChange={(v) => setUtilityType(v)}
                      style={{ width: 160 }}
                      options={[
                        { value: 'Electricity', label: 'Electricity (kWh)' },
                        { value: 'Water', label: 'Water (m³)' },
                      ]}
                    />
                  </Space>
                }
                style={{ borderColor: '#E2E8F0', height: '100%' }}
              >
                {abnormal.length === 0 ? (
                  <EmptyState
                    title="No abnormal usage alerts"
                    description={`No rooms exceeded the abnormal usage threshold for ${toMonth}.`}
                  />
                ) : (
                  <Table<AbnormalUsageDto>
                    rowKey={(r) => `${r.roomId}-${r.month}-${r.utilityType}`}
                    columns={abnormalColumns}
                    dataSource={abnormal}
                    pagination={false}
                    size="small"
                  />
                )}
              </Card>
            </Col>

            <Col xs={24} lg={12}>
              <Card
                title="Overdue invoices"
                size="small"
                extra={
                  canOpenInvoices && (
                    <Button type="link" size="small" onClick={() => navigate('/invoices?overdue=true')}>
                      View all {summary.overdueInvoiceCount}
                    </Button>
                  )
                }
                style={{ borderColor: '#E2E8F0', height: '100%' }}
              >
                {summary.overdueInvoiceCount === 0 ? (
                  <EmptyState title="No overdue invoices" description="Nothing is past its due date today." />
                ) : !canOpenInvoices ? (
                  <div>
                    <div className="tabular-nums" style={{ fontSize: 22, fontWeight: 700, color: '#0F172A' }}>
                      <MoneyText amount={summary.overdueAmount} />
                    </div>
                    <div style={{ fontSize: 13, color: '#64748B', marginTop: 4 }}>
                      {summary.overdueInvoiceCount} invoices are past due as of today, across all months.
                    </div>
                  </div>
                ) : overdueInvoicesQuery.isLoading ? (
                  <LoadingState rows={3} />
                ) : overdueInvoicesQuery.isError ? (
                  <ErrorState error={overdueInvoicesQuery.error} onRetry={overdueInvoicesQuery.refetch} />
                ) : (
                  <Table<Invoice>
                    rowKey="id"
                    columns={overdueColumns}
                    dataSource={overdueInvoicesQuery.data?.items ?? []}
                    pagination={false}
                    size="small"
                    onRow={() => ({
                      onClick: () => navigate('/invoices?overdue=true'),
                      style: { cursor: 'pointer' },
                    })}
                  />
                )}
              </Card>
            </Col>
          </Row>
        </div>
      ) : null}
    </div>
  );
};
