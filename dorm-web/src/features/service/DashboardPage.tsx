import React, { useMemo, useState } from 'react';
import {
  ArrowRightOutlined,
  DownloadOutlined,
  WarningOutlined,
} from '@ant-design/icons';
import { useQuery } from '@tanstack/react-query';
import { Button, Card, Col, Input, Row, Select, Space, Table } from 'antd';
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
import {
  EmptyState,
  ErrorState,
  LoadingState,
  MoneyText,
  StatusTag,
} from '../../components/common';
import { PageHeader } from '../../layouts/PageHeader';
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

function defaultMonthRange(): { from: string; to: string } {
  const now = new Date();
  const toY = now.getFullYear();
  const toM = now.getMonth() + 1;
  const fromDate = new Date(toY, toM - 6, 1);
  const pad = (n: number) => String(n).padStart(2, '0');
  return {
    from: `${fromDate.getFullYear()}-${pad(fromDate.getMonth() + 1)}`,
    to: `${toY}-${pad(toM)}`,
  };
}

export const DashboardPage: React.FC = () => {
  const navigate = useNavigate();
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
      utilityType,
    }),
    [fromMonth, toMonth, buildingId, utilityType],
  );

  const summaryQuery = useQuery({
    queryKey: ['dashboard-summary', queryParams],
    queryFn: () => serviceApi.getDashboardSummary(queryParams),
  });

  const byBuildingQuery = useQuery({
    queryKey: ['dashboard-by-building', queryParams],
    queryFn: () => serviceApi.getDashboardByBuilding(queryParams),
  });

  const monthlyQuery = useQuery({
    queryKey: ['dashboard-monthly', queryParams],
    queryFn: () => serviceApi.getDashboardMonthly(queryParams),
  });

  const abnormalQuery = useQuery({
    queryKey: ['dashboard-abnormal-usage', queryParams],
    queryFn: () => serviceApi.getDashboardAbnormalUsage(queryParams),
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
      'Mã tòa nhà',
      'Tên tòa nhà',
      'Số phòng',
      'Tổng giường',
      'Giường khả dụng',
      'Giường đang ở',
      'Tỷ lệ lấp đầy (%)',
      'Điện (kWh)',
      'Nước (m3)',
      'Tiền lập hóa đơn (VND)',
      'Doanh thu (VND)',
      'Còn nợ (VND)',
      'Sửa chữa đang mở',
      'Sửa chữa hoàn thành',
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
      title: 'OPEN REPAIRS',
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

  return (
    <div>
      <PageHeader
        eyebrow={`OVERVIEW · ${fromMonth} → ${toMonth}`}
        title="Dashboard"
        subtitle="Tổng quan sức chứa ký túc xá, tiêu thụ điện nước, tài chính và yêu cầu bảo trì."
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
          onChange={(e) => setFromMonth(e.target.value)}
          style={{ width: 155 }}
          aria-label="From month"
        />
        <Input
          type="month"
          value={toMonth}
          onChange={(e) => setToMonth(e.target.value)}
          style={{ width: 155 }}
          aria-label="To month"
        />
        <Select
          allowClear
          placeholder="All buildings"
          value={buildingId}
          onChange={(v) => setBuildingId(v)}
          style={{ width: 180 }}
          options={(byBuilding?.items ?? [])
            .filter((b) => b.buildingId !== null)
            .map((b) => ({
              value: b.buildingId!,
              label: `${b.buildingCode} · ${b.buildingName}`,
            }))}
        />
        <Select
          allowClear
          placeholder="All utilities"
          value={utilityType}
          onChange={(v) => setUtilityType(v)}
          style={{ width: 160 }}
          options={[
            { value: 'Electricity', label: 'Electricity (kWh)' },
            { value: 'Water', label: 'Water (m³)' },
          ]}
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
                  {summary.beds.maintenanceBeds} maintenance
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
                  Outstanding: <MoneyText amount={summary.outstandingCharges} compact />
                </div>
              </Card>
            </Col>

            <Col xs={24} sm={12} lg={5} style={{ flex: '1 1 180px' }}>
              <Card
                size="small"
                hoverable
                onClick={() => navigate('/invoices?overdue=true')}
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
                  {summary.overdueInvoiceCount} invoices past due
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
                  Water: {summary.waterM3} m³
                </div>
              </Card>
            </Col>

            <Col xs={24} sm={12} lg={5} style={{ flex: '1 1 180px' }}>
              <Card
                size="small"
                hoverable
                onClick={() => navigate('/repairs')}
                style={{ borderColor: '#E2E8F0', height: '100%' }}
              >
                <div style={{ fontSize: 11, fontWeight: 600, color: '#64748B', letterSpacing: '0.05em' }}>
                  OPEN REPAIRS
                </div>
                <div className="tabular-nums" style={{ fontSize: 26, fontWeight: 700, color: '#2563EB', margin: '4px 0' }}>
                  {summary.repairs.openRepairs}
                </div>
                <div style={{ fontSize: 12, color: '#64748B', display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                  <span>
                    {summary.repairs.submitted} sub · {summary.repairs.assigned} asg · {summary.repairs.inProgress} wip
                  </span>
                  <span style={{ color: '#2563EB', fontWeight: 600 }}>
                    Board <ArrowRightOutlined />
                  </span>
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
                size="small"
                style={{ borderColor: '#E2E8F0', height: '100%' }}
              >
                <div style={{ width: '100%', height: 240 }}>
                  {repairPieData.length === 0 ? (
                    <EmptyState title="Chưa có đơn sửa chữa" description="Trong khoảng tháng đã chọn." />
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
                      <span className="tabular-nums">{byBuilding.total.occupiedBeds}</span>
                    </Table.Summary.Cell>
                    <Table.Summary.Cell index={4} align="right">
                      <span className="tabular-nums">
                        {byBuilding.total.occupancyRate === null
                          ? 'N/A'
                          : `${byBuilding.total.occupancyRate.toFixed(1)}%`}
                      </span>
                    </Table.Summary.Cell>
                    <Table.Summary.Cell index={5} align="right">
                      <span className="tabular-nums">
                        {byBuilding.total.electricityKwh} / {byBuilding.total.waterM3}
                      </span>
                    </Table.Summary.Cell>
                    <Table.Summary.Cell index={6} align="right">
                      <MoneyText amount={byBuilding.total.revenue} compact />
                    </Table.Summary.Cell>
                    <Table.Summary.Cell index={7} align="right">
                      <MoneyText amount={byBuilding.total.outstandingAmount} compact />
                    </Table.Summary.Cell>
                    <Table.Summary.Cell index={8} align="right">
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
              <Card title="Abnormal usage" size="small" style={{ borderColor: '#E2E8F0', height: '100%' }}>
                {abnormal.length === 0 ? (
                  <EmptyState
                    title="Không có cảnh báo tiêu thụ bất thường"
                    description="Dữ liệu sẽ tự cập nhật khi có chỉ số điện nước (module Billing)."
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
                  <Button type="link" size="small" onClick={() => navigate('/invoices?overdue=true')}>
                    View all {summary.overdueInvoiceCount}
                  </Button>
                }
                style={{ borderColor: '#E2E8F0', height: '100%' }}
              >
                <EmptyState
                  title="Không có hóa đơn quá hạn"
                  description="Danh sách hóa đơn quá hạn sẽ hiển thị khi module Billing (M2) được ghép."
                />
              </Card>
            </Col>
          </Row>
        </div>
      ) : null}
    </div>
  );
};
