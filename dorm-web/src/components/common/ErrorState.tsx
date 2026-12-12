import React from 'react';
import { ExclamationCircleOutlined, ReloadOutlined } from '@ant-design/icons';
import { Button } from 'antd';
import { parseApiError } from '../../api/client';

export interface ErrorStateProps {
  error?: unknown;
  title?: string;
  message?: string;
  onRetry?: () => void;
}

export const ErrorState: React.FC<ErrorStateProps> = ({
  error,
  title = "We couldn't load this page",
  message,
  onRetry,
}) => {
  const parsed = error ? parseApiError(error) : null;
  const detail =
    message ??
    parsed?.message ??
    'The server did not respond in time. Check your connection, then try again.';

  return (
    <div
      role="alert"
      style={{
        backgroundColor: '#FEF2F2',
        border: '1px solid #FCA5A5',
        borderRadius: 8,
        padding: '20px 24px',
        display: 'flex',
        alignItems: 'flex-start',
        gap: 14,
      }}
    >
      <ExclamationCircleOutlined style={{ fontSize: 20, color: '#DC2626', marginTop: 2 }} />
      <div style={{ flex: 1 }}>
        <div style={{ fontWeight: 600, fontSize: 15, color: '#991B1B', marginBottom: 4 }}>
          {title}
        </div>
        <div style={{ fontSize: 13, color: '#7F1D1D', marginBottom: onRetry ? 12 : 0 }}>
          {parsed?.ruleCode ? `[${parsed.ruleCode}] ` : ''}
          {detail}
        </div>
        {onRetry && (
          <Button icon={<ReloadOutlined />} onClick={onRetry} size="small">
            Try again
          </Button>
        )}
      </div>
    </div>
  );
};
