import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Alert, Button, Drawer, Space } from 'antd';
import { ConfirmModal, ListPage, StatusTag } from '../../../components/common';
import { errorText, useHousingMutation } from '../buildings/api';
import { ListFilters } from '../buildings/listControls';
import { useClampPage, useListState } from '../buildings/listHooks';
import { residentApi, type Resident } from './api';
import { ResidentFormModal } from './ResidentFormModal';
import { ResidentInfo } from './ResidentInfo';

const STATUSES = ['Pending', 'Approved', 'Rejected', 'Inactive'];

type Action = 'approve' | 'reject' | 'deactivate';

const CONFIRM: Record<Action, { title: string; description: string; confirmText: string }> = {
  approve: { title: 'Approve resident?', description: 'The profile will be set to Approved and can receive a contract.', confirmText: 'Approve' },
  reject: { title: 'Reject resident?', description: 'Rejected is a final status and cannot be changed (BR-08).', confirmText: 'Reject' },
  deactivate: { title: 'Mark resident inactive?', description: 'This is only allowed when no contract ends today or later (BR-09).', confirmText: 'Mark inactive' },
};

interface ResidentListProps {
  canWrite: boolean;
  initialStatus?: string;
  tabs: React.ReactNode;
}

export function ResidentList({ canWrite, initialStatus, tabs }: ResidentListProps) {
  const list = useListState('fullName:asc', STATUSES.find((s) => s === initialStatus));
  const params = { ...list.query, status: list.status };
  const { data, isLoading, isError, error, refetch } = useQuery({
    queryKey: ['housing', 'residents', params],
    queryFn: () => residentApi.list(params),
  });
  useClampPage(list, data);

  // Giữ bản ghi đang xem để Drawer không đóng khi dòng rời khỏi bộ lọc sau khi duyệt.
  const [selected, setSelected] = useState<Resident>();
  const current = data?.items.find((r) => r.id === selected?.id) ?? selected;
  const [action, setAction] = useState<Action>();
  const [editing, setEditing] = useState(false);

  const run = useHousingMutation(async ({ kind, resident, note }: { kind: Action; resident: Resident; note?: string }) => {
    if (kind === 'approve') await residentApi.approve(resident.id);
    else if (kind === 'reject') await residentApi.reject(resident.id, note ?? '');
    else {
      const { fullName, dateOfBirth, phone, email } = resident;
      await residentApi.update(resident.id, { fullName, dateOfBirth, phone, email, status: 'Inactive' });
    }
  });

  const open = (resident: Resident) => {
    run.reset();
    setSelected(resident);
  };

  const confirm = (note?: string) => {
    if (!action || !current) return;
    const kind = action;
    const resident = current;
    run.mutate(
      { kind, resident, note },
      {
        onSuccess: () => setSelected({ ...resident, status: { approve: 'Approved', reject: 'Rejected', deactivate: 'Inactive' }[kind], reviewNote: note ?? resident.reviewNote }),
        onSettled: () => setAction(undefined),
      },
    );
  };

  return (
    <>
      <ListPage<Resident>
        header={{ eyebrow: 'HOUSING', title: 'Residents & contracts', subtitle: 'Review profiles and manage residents.' }}
        filters={
          <>
            {tabs}
            <ListFilters
              list={list}
              searchPlaceholder="Name, student code or email"
              statuses={STATUSES}
              sorts={[
                { value: 'fullName:asc', label: 'Name A → Z' },
                { value: 'fullName:desc', label: 'Name Z → A' },
                { value: 'studentCode:asc', label: 'Student code A → Z' },
                { value: 'createdAt:desc', label: 'Newest first' },
              ]}
            />
          </>
        }
        rowKey="id"
        data={data}
        isLoading={isLoading}
        isError={isError}
        error={error}
        onRetry={() => void refetch()}
        page={list.page}
        pageSize={list.pageSize}
        onPageChange={list.setPage}
        onRowClick={open}
        emptyTitle="No residents found"
        columns={[
          {
            title: 'Student code',
            dataIndex: 'studentCode',
            render: (code: string, resident) => (
              <Button type="link" style={{ padding: 0 }} aria-label={`Open resident ${code}`} onClick={(e) => { e.stopPropagation(); open(resident); }}>
                {code}
              </Button>
            ),
          },
          { title: 'Full name', dataIndex: 'fullName' },
          { title: 'Email', dataIndex: 'email' },
          { title: 'Phone', dataIndex: 'phone' },
          { title: 'Status', render: (_, r) => <StatusTag status={r.status} /> },
        ]}
      />

      <Drawer title="Resident" open={Boolean(current)} onClose={() => setSelected(undefined)} size={480}>
        {current && (
          <Space orientation="vertical" size="middle" style={{ width: '100%' }}>
            {run.isError && <Alert type="error" showIcon title={errorText(run.error)} />}
            <ResidentInfo resident={current} />
            {canWrite && (
              <Space wrap>
                <Button onClick={() => setEditing(true)}>Edit</Button>
                {current.status === 'Pending' && (
                  <>
                    <Button type="primary" onClick={() => setAction('approve')}>Approve</Button>
                    <Button danger onClick={() => setAction('reject')}>Reject</Button>
                  </>
                )}
                {current.status === 'Approved' && (
                  <Button danger onClick={() => setAction('deactivate')}>Mark inactive</Button>
                )}
              </Space>
            )}
          </Space>
        )}
      </Drawer>

      <ConfirmModal
        open={Boolean(action)}
        {...(action ? CONFIRM[action] : { title: '' })}
        cancelText="Cancel"
        danger={action !== 'approve'}
        requireReason={action === 'reject'}
        loading={run.isPending}
        onConfirm={confirm}
        onCancel={() => setAction(undefined)}
      />

      {editing && current && (
        <ResidentFormModal
          resident={current}
          onClose={() => {
            setEditing(false);
            // Dòng có thể đã rời trang hiện tại; đóng Drawer để không hiện dữ liệu cũ.
            setSelected(undefined);
          }}
        />
      )}
    </>
  );
}
