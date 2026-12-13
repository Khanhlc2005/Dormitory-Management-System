import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Alert, Button, Card, Space } from 'antd';
import { EmptyState, ErrorState, LoadingState } from '../../../components/common';
import { PageHeader } from '../../../layouts/PageHeader';
import { residentApi } from './api';
import { ResidentFormModal } from './ResidentFormModal';
import { ResidentInfo } from './ResidentInfo';

const NOTICE: Record<string, string> = {
  Pending: 'Hồ sơ đang chờ duyệt. Trong lúc này bạn chỉ xem được hồ sơ của mình (BR-07).',
  Rejected: 'Hồ sơ đã bị từ chối (xem ghi chú bên dưới).',
  Inactive: 'Hồ sơ đã ngừng hoạt động.',
};

/** Resident xem hồ sơ của mình; server chỉ trả hồ sơ đó. */
export function MyProfile() {
  const { data, isLoading, isError, error, refetch } = useQuery({
    queryKey: ['housing', 'my-profile'],
    queryFn: () => residentApi.list({}),
  });
  const [editing, setEditing] = useState(false);
  const resident = data?.items[0];

  return (
    <div style={{ maxWidth: 640 }}>
      <PageHeader
        eyebrow="MY ACCOUNT"
        title="My profile"
        subtitle="Hồ sơ cư dân của bạn."
        actions={resident?.status === 'Approved' && <Button onClick={() => setEditing(true)}>Edit profile</Button>}
      />
      {isLoading ? (
        <LoadingState rows={6} />
      ) : isError ? (
        <ErrorState error={error} onRetry={() => void refetch()} />
      ) : !resident ? (
        <EmptyState title="No resident profile" description="Tài khoản này chưa có hồ sơ cư dân." />
      ) : (
        <Space orientation="vertical" size="middle" style={{ width: '100%' }}>
          {NOTICE[resident.status] && <Alert type="info" showIcon title={NOTICE[resident.status]} />}
          <Card>
            <ResidentInfo resident={resident} />
          </Card>
        </Space>
      )}
      {editing && resident && <ResidentFormModal resident={resident} onClose={() => setEditing(false)} />}
    </div>
  );
}
