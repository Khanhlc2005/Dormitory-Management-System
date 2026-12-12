import React from 'react';
import { Tag } from 'antd';

type StatusTone = 'success' | 'info' | 'processing' | 'warning' | 'danger' | 'neutral';

const TONE_STYLES: Record<StatusTone, { bg: string; color: string; border: string }> = {
  success: { bg: '#ECFDF5', color: '#047857', border: '#A7F3D0' },
  info: { bg: '#EFF6FF', color: '#1D4ED8', border: '#BFDBFE' },
  processing: { bg: '#F5F3FF', color: '#6D28D9', border: '#DDD6FE' },
  warning: { bg: '#FFFBEB', color: '#B45309', border: '#FDE68A' },
  danger: { bg: '#FEF2F2', color: '#B91C1C', border: '#FECACA' },
  neutral: { bg: '#F1F5F9', color: '#475569', border: '#E2E8F0' },
};

const STATUS_MAP: Record<string, { tone: StatusTone; label?: string }> = {
  // Repair statuses
  Submitted: { tone: 'info', label: 'Submitted' },
  Assigned: { tone: 'info', label: 'Assigned' },
  InProgress: { tone: 'processing', label: 'In progress' },
  Completed: { tone: 'success', label: 'Completed' },
  Rejected: { tone: 'danger', label: 'Rejected' },
  Cancelled: { tone: 'danger', label: 'Cancelled' },

  // Housing & Resident & Contract
  Available: { tone: 'success' },
  Active: { tone: 'success' },
  Approved: { tone: 'success' },
  Occupied: { tone: 'processing' },
  Maintenance: { tone: 'warning' },
  Pending: { tone: 'warning' },
  Inactive: { tone: 'neutral' },
  Terminated: { tone: 'neutral' },
  Expired: { tone: 'neutral' },

  // Billing & Invoices
  Paid: { tone: 'success' },
  PartiallyPaid: { tone: 'warning', label: 'Partially paid' },
  Unpaid: { tone: 'info' },
  Overdue: { tone: 'warning' },

  // Abnormal usage
  High: { tone: 'warning', label: 'High' },
  Low: { tone: 'info', label: 'Low' },
  Zero: { tone: 'danger', label: 'Zero · occupied' },

  // Audit actions
  Create: { tone: 'success' },
  Update: { tone: 'neutral' },
  Delete: { tone: 'danger' },
  ApproveResident: { tone: 'success' },
  RejectResident: { tone: 'danger' },
  CreateContract: { tone: 'success' },
  TerminateContract: { tone: 'warning' },
  GenerateInvoices: { tone: 'info' },
  ImportReadingsXml: { tone: 'info' },
  RecordPayment: { tone: 'success' },
  CancelInvoice: { tone: 'warning' },
  AssignRequest: { tone: 'info' },
  ChangeRequestStatus: { tone: 'processing' },
};

export interface StatusTagProps {
  status: string;
  label?: string;
}

export const StatusTag: React.FC<StatusTagProps> = ({ status, label }) => {
  const entry = STATUS_MAP[status] ?? { tone: 'neutral' as StatusTone };
  const style = TONE_STYLES[entry.tone];

  return (
    <Tag
      style={{
        backgroundColor: style.bg,
        color: style.color,
        borderColor: style.border,
        borderRadius: 999,
        paddingInline: 10,
        fontWeight: 500,
        fontSize: 12,
        marginInlineEnd: 0,
      }}
    >
      {label ?? entry.label ?? status}
    </Tag>
  );
};
