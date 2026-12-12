import React from 'react';
import { Empty } from 'antd';

export interface EmptyStateProps {
  title?: string;
  description?: string;
  action?: React.ReactNode;
}

export const EmptyState: React.FC<EmptyStateProps> = ({
  title = 'Không có dữ liệu',
  description = 'Thử thay đổi bộ lọc hoặc mở rộng khoảng thời gian tìm kiếm.',
  action,
}) => (
  <div
    style={{
      background: '#FFFFFF',
      border: '1px solid #E2E8F0',
      borderRadius: 8,
      padding: '48px 24px',
      textAlign: 'center',
    }}
  >
    <Empty
      image={Empty.PRESENTED_IMAGE_SIMPLE}
      description={
        <div>
          <div style={{ fontWeight: 600, fontSize: 15, color: '#0F172A', marginBottom: 4 }}>
            {title}
          </div>
          <div style={{ fontSize: 13, color: '#64748B' }}>{description}</div>
        </div>
      }
    >
      {action}
    </Empty>
  </div>
);
