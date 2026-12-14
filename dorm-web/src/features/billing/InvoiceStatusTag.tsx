import React from 'react';
import { StatusTag } from '../../components/common';
import type { Invoice } from './api';

/** Overdue không lưu trong DB, server tính lúc đọc (BR-32). */
export const InvoiceStatusTag: React.FC<{ invoice: Invoice }> = ({ invoice }) =>
  invoice.isOverdue ? <StatusTag status="Overdue" /> : <StatusTag status={invoice.status} />;
