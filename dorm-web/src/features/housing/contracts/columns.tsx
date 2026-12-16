import type { TableProps } from 'antd';
import { MoneyText, StatusTag } from '../../../components/common';
import type { Contract } from './api';

/** Cột dùng chung cho bảng của Admin/Finance/Manager và của Resident. */
export const contractColumns: NonNullable<TableProps<Contract>['columns']> = [
  { title: 'Room', render: (_, c) => `${c.buildingCode} · ${c.roomNumber}` },
  { title: 'Start date', dataIndex: 'startDate' },
  { title: 'End date', dataIndex: 'endDate' },
  { title: 'Monthly rent', dataIndex: 'monthlyRent', align: 'right', render: (rent: number) => <MoneyText amount={rent} /> },
  {
    title: 'Status',
    render: (_, c) => (
      <>
        <StatusTag status={c.displayStatus} />
        {c.terminationReason && <div style={{ fontSize: 12, color: '#64748B', maxWidth: 240 }}>{c.terminationReason}</div>}
      </>
    ),
  },
];
