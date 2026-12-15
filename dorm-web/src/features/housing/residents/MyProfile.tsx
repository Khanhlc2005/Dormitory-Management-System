import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Alert, Button, Card, Space } from 'antd';
import { EmptyState, ErrorState, LoadingState } from '../../../components/common';
import { PageHeader } from '../../../layouts/PageHeader';
import { MyContracts } from '../contracts/MyContracts';
import { residentApi } from './api';
import { ResidentFormModal } from './ResidentFormModal';
import { ResidentInfo } from './ResidentInfo';

const NOTICE: Record<string, string> = {
  Pending: 'Your profile is awaiting approval. For now, you can only view your own profile (BR-07).',
  Rejected: 'Your profile was rejected (see the note below).',
  Inactive: 'Your profile is inactive.',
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
    <Space orientation="vertical" size="large" style={{ width: '100%' }}>
      <div style={{ maxWidth: 640 }}>
        <PageHeader
          eyebrow="MY ACCOUNT"
          title="My profile"
          subtitle="Your resident profile."
          actions={resident?.status === 'Approved' && <Button onClick={() => setEditing(true)}>Edit profile</Button>}
        />
        {isLoading ? (
          <LoadingState rows={6} />
        ) : isError ? (
          <ErrorState error={error} onRetry={() => void refetch()} />
        ) : !resident ? (
          <EmptyState title="No resident profile" description="This account does not have a resident profile yet." />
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
      <MyContracts />
    </Space>
  );
}
