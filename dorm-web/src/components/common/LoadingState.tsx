import React from 'react';
import { Card, Col, Row, Skeleton } from 'antd';

export interface LoadingStateProps {
  kpiCount?: number;
  rows?: number;
}

export const LoadingState: React.FC<LoadingStateProps> = ({ kpiCount = 0, rows = 6 }) => (
  <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
    {kpiCount > 0 && (
      <Row gutter={[12, 12]}>
        {Array.from({ length: kpiCount }).map((_, idx) => (
          <Col key={idx} xs={24} sm={12} md={Math.floor(24 / Math.min(kpiCount, 4))} flex="1">
            <Card size="small" style={{ borderColor: '#E2E8F0' }}>
              <Skeleton active title={{ width: '50%' }} paragraph={{ rows: 2, width: ['70%', '90%'] }} />
            </Card>
          </Col>
        ))}
      </Row>
    )}
    <Card style={{ borderColor: '#E2E8F0' }}>
      <Skeleton active paragraph={{ rows }} />
    </Card>
  </div>
);
