import React from 'react';
import { Card, Table } from 'antd';
import type { TableProps } from 'antd';
import type { PagedResult } from '../../api/types';
import { PageHeader, type PageHeaderProps } from '../../layouts/PageHeader';
import { EmptyState } from './EmptyState';
import { ErrorState } from './ErrorState';
import { LoadingState } from './LoadingState';

export interface ListPageProps<T extends object> {
  header: PageHeaderProps;
  filters?: React.ReactNode;
  data?: PagedResult<T>;
  columns: TableProps<T>['columns'];
  rowKey: TableProps<T>['rowKey'];
  isLoading?: boolean;
  isError?: boolean;
  error?: unknown;
  onRetry?: () => void;
  page: number;
  pageSize: number;
  onPageChange: (page: number, pageSize: number) => void;
  onRowClick?: (record: T) => void;
  emptyTitle?: string;
  emptyDescription?: string;
}

export function ListPage<T extends object>({
  header,
  filters,
  data,
  columns,
  rowKey,
  isLoading,
  isError,
  error,
  onRetry,
  page,
  pageSize,
  onPageChange,
  onRowClick,
  emptyTitle,
  emptyDescription,
}: ListPageProps<T>) {
  return (
    <div>
      <PageHeader {...header} />

      {filters && (
        <div
          style={{
            display: 'flex',
            flexWrap: 'wrap',
            gap: 12,
            alignItems: 'center',
            marginBottom: 16,
          }}
        >
          {filters}
        </div>
      )}

      {isLoading ? (
        <LoadingState rows={6} />
      ) : isError ? (
        <ErrorState error={error} onRetry={onRetry} />
      ) : !data || data.items.length === 0 ? (
        <EmptyState title={emptyTitle} description={emptyDescription} />
      ) : (
        <Card
          styles={{ body: { padding: 0 } }}
          style={{ borderColor: '#E2E8F0', overflow: 'hidden' }}
        >
          <Table<T>
            rowKey={rowKey}
            columns={columns}
            dataSource={data.items}
            size="middle"
            scroll={{ x: 'max-content' }}
            onRow={
              onRowClick
                ? (record) => ({
                    onClick: () => onRowClick(record),
                    style: { cursor: 'pointer' },
                  })
                : undefined
            }
            pagination={{
              current: page,
              pageSize,
              total: data.totalCount,
              showSizeChanger: true,
              pageSizeOptions: [10, 20, 50],
              showTotal: (total, range) => `Showing ${range[0]}–${range[1]} of ${total}`,
              onChange: (nextPage, nextSize) => onPageChange(nextPage, nextSize),
              style: { padding: '12px 16px', margin: 0 },
            }}
          />
        </Card>
      )}
    </div>
  );
}
