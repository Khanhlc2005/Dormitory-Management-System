import React from 'react';

export interface MoneyTextProps {
  amount: number | null | undefined;
  compact?: boolean;
  className?: string;
  style?: React.CSSProperties;
}

const fullFormatter = new Intl.NumberFormat('vi-VN', {
  maximumFractionDigits: 0,
});

export function formatVnd(amount: number | null | undefined, compact = false): string {
  if (amount === null || amount === undefined || Number.isNaN(amount)) return '—';
  if (compact) {
    const abs = Math.abs(amount);
    if (abs >= 1_000_000_000) return `${(amount / 1_000_000_000).toFixed(1)}B ₫`;
    if (abs >= 1_000_000) return `${(amount / 1_000_000).toFixed(1)}M ₫`;
    if (abs >= 1_000) return `${(amount / 1_000).toFixed(0)}K ₫`;
  }
  return `${fullFormatter.format(amount)} ₫`;
}

export const MoneyText: React.FC<MoneyTextProps> = ({ amount, compact = false, className, style }) => (
  <span className={`tabular-nums ${className ?? ''}`.trim()} style={style}>
    {formatVnd(amount, compact)}
  </span>
);
