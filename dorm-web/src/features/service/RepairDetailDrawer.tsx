import React, { useEffect, useState } from 'react';
import {
  CheckCircleOutlined,
  PlayCircleOutlined,
  UserOutlined,
} from '@ant-design/icons';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Button,
  Divider,
  Drawer,
  Input,
  message,
  Radio,
  Space,
  Timeline,
  Typography,
} from 'antd';
import { parseApiError } from '../../api/client';
import { useAuth } from '../../auth/AuthContext';
import { ROLES } from '../../auth/roles';
import { ConfirmModal, ErrorState, LoadingState, StatusTag } from '../../components/common';
import { serviceApi } from './serviceApi';
import { formatVnDateTime } from './utils';

interface RepairDetailDrawerProps {
  repairId: number | null;
  onClose: () => void;
}

export const RepairDetailDrawer: React.FC<RepairDetailDrawerProps> = ({ repairId, onClose }) => {
  const { user } = useAuth();
  const queryClient = useQueryClient();

  const [selectedStaffId, setSelectedStaffId] = useState<number | null>(null);
  const [assignNote, setAssignNote] = useState('');
  const [modalAction, setModalAction] = useState<'Reject' | 'Complete' | 'Cancel' | null>(null);

  const isAdmin = user?.role === ROLES.DormitoryAdmin;
  const isStaff = user?.role === ROLES.MaintenanceStaff;
  const isResident = user?.role === ROLES.Resident;

  const {
    data: detail,
    isLoading,
    isError,
    error,
    refetch,
  } = useQuery({
    queryKey: ['repair-detail', repairId],
    queryFn: () => serviceApi.getRepair(repairId!),
    enabled: repairId !== null,
  });

  const { data: staffList = [] } = useQuery({
    queryKey: ['repair-assignable-staff'],
    queryFn: serviceApi.listAssignableStaff,
    enabled: repairId !== null && isAdmin,
  });

  useEffect(() => {
    if (detail) {
      setSelectedStaffId(detail.currentAssignment?.staffId ?? staffList[0]?.id ?? null);
      setAssignNote('');
    }
  }, [detail, staffList]);

  const invalidateAll = () => {
    queryClient.invalidateQueries({ queryKey: ['repairs'] });
    queryClient.invalidateQueries({ queryKey: ['repair-detail', repairId] });
    queryClient.invalidateQueries({ queryKey: ['sidebar-open-repairs'] });
    queryClient.invalidateQueries({ queryKey: ['dashboard-summary'] });
    queryClient.invalidateQueries({ queryKey: ['dashboard-by-building'] });
    queryClient.invalidateQueries({ queryKey: ['audit-logs'] });
    queryClient.invalidateQueries({ queryKey: ['repair-assignable-staff'] });
  };

  const assignMutation = useMutation({
    mutationFn: (payload: { staffId: number; note?: string }) =>
      serviceApi.assignRepair(repairId!, payload),
    onSuccess: () => {
      message.success('Maintenance staff assigned.');
      setAssignNote('');
      invalidateAll();
    },
    onError: (err) => message.error(parseApiError(err).message),
  });

  const statusMutation = useMutation({
    mutationFn: (payload: {
      action: 'Start' | 'Complete' | 'Reject' | 'Cancel';
      note?: string;
      resolutionNote?: string;
    }) => serviceApi.changeRepairStatus(repairId!, payload),
    onSuccess: (updated) => {
      message.success(`Status changed to ${updated.status}.`);
      setModalAction(null);
      invalidateAll();
    },
    onError: (err) => message.error(parseApiError(err).message),
  });

  const canAssign =
    isAdmin &&
    detail &&
    ['Submitted', 'Assigned', 'InProgress'].includes(detail.status);

  const canReject = isAdmin && detail?.status === 'Submitted';

  const isAssignedToMe =
    isStaff && detail?.currentAssignment?.staffId === user?.id;

  const canStart = (isAssignedToMe || isAdmin) && detail?.status === 'Assigned';
  const canComplete = (isAssignedToMe || isAdmin) && detail?.status === 'InProgress';
  const canCancel = isResident && detail?.status === 'Submitted';

  return (
    <>
      <Drawer
        open={repairId !== null}
        onClose={onClose}
        width={480}
        title={
          detail ? (
            <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
              <span className="tabular-nums" style={{ fontWeight: 700, fontSize: 15 }}>
                {detail.requestNo}
              </span>
              <StatusTag status={detail.status} />
            </div>
          ) : (
            'Request detail'
          )
        }
      >
        {isLoading ? (
          <LoadingState rows={5} />
        ) : isError ? (
          <ErrorState error={error} onRetry={refetch} />
        ) : detail ? (
          <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
            {/* Header Info */}
            <div>
              <Typography.Title level={5} style={{ margin: '0 0 4px', color: '#0F172A' }}>
                {detail.title}
              </Typography.Title>
              <div style={{ fontSize: 13, color: '#64748B', marginBottom: 10 }}>
                Room <strong>{detail.roomNumber}</strong> (Building {detail.buildingCode}) ·{' '}
                {detail.residentName ?? detail.createdByName}
              </div>
              <div
                style={{
                  background: '#F8FAFC',
                  border: '1px solid #E2E8F0',
                  borderRadius: 6,
                  padding: '10px 12px',
                  fontSize: 13,
                  color: '#334155',
                  whiteSpace: 'pre-wrap',
                }}
              >
                {detail.description || 'No additional description.'}
              </div>
            </div>

            {/* Current Assignment */}
            {detail.currentAssignment && (
              <div
                style={{
                  background: '#EFF6FF',
                  border: '1px solid #BFDBFE',
                  borderRadius: 6,
                  padding: '10px 12px',
                  fontSize: 13,
                }}
              >
                <div style={{ fontWeight: 600, color: '#1E3A8A', marginBottom: 2 }}>
                  <UserOutlined style={{ marginRight: 6 }} />
                  Assigned to: {detail.currentAssignment.staffName}
                  {detail.currentAssignment.staffCode
                    ? ` (${detail.currentAssignment.staffCode})`
                    : ''}
                </div>
                <div style={{ fontSize: 12, color: '#475569' }}>
                  By {detail.currentAssignment.assignedByName} ·{' '}
                  <span className="tabular-nums">
                    {formatVnDateTime(detail.currentAssignment.assignedAt)}
                  </span>
                </div>
                {detail.currentAssignment.note && (
                  <div style={{ fontSize: 12, color: '#334155', marginTop: 4 }}>
                    Note: {detail.currentAssignment.note}
                  </div>
                )}
              </div>
            )}

            {/* Resolution Note */}
            {detail.resolutionNote && (
              <div
                style={{
                  background: '#ECFDF5',
                  border: '1px solid #A7F3D0',
                  borderRadius: 6,
                  padding: '10px 12px',
                  fontSize: 13,
                }}
              >
                <div style={{ fontWeight: 600, color: '#047857', marginBottom: 2 }}>
                  Resolution note
                </div>
                <div style={{ color: '#065F46' }}>{detail.resolutionNote}</div>
                {detail.completedAt && (
                  <div className="tabular-nums" style={{ fontSize: 11, color: '#047857', marginTop: 4 }}>
                    Completed at: {formatVnDateTime(detail.completedAt)}
                  </div>
                )}
              </div>
            )}

            {/* Role-based Action Area */}
            {(canAssign || canStart || canComplete || canReject || canCancel) && (
              <>
                <Divider style={{ margin: '4px 0' }} />

                {canAssign && (
                  <div style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
                    <div style={{ fontSize: 13, fontWeight: 600, color: '#0F172A' }}>
                      {detail.currentAssignment ? 'Reassign to staff' : 'Assign to staff'}
                    </div>
                    <Radio.Group
                      value={selectedStaffId}
                      onChange={(e) => setSelectedStaffId(e.target.value)}
                      style={{ display: 'flex', flexDirection: 'column', gap: 6 }}
                    >
                      {staffList.map((s) => (
                        <Radio key={s.id} value={s.id}>
                          <span style={{ fontWeight: 500 }}>{s.fullName}</span>{' '}
                          {s.staffCode && (
                            <span className="tabular-nums" style={{ color: '#64748B', fontSize: 12 }}>
                              {s.staffCode}
                            </span>
                          )}{' '}
                          <span className="tabular-nums" style={{ color: '#2563EB', fontSize: 12 }}>
                            · {s.openJobsCount} open jobs
                          </span>
                        </Radio>
                      ))}
                    </Radio.Group>
                    <Input
                      placeholder="Note for the staff member (optional)"
                      maxLength={500}
                      value={assignNote}
                      onChange={(e) => setAssignNote(e.target.value)}
                    />
                    <Space>
                      <Button
                        type="primary"
                        disabled={!selectedStaffId}
                        loading={assignMutation.isPending}
                        onClick={() =>
                          selectedStaffId &&
                          assignMutation.mutate({
                            staffId: selectedStaffId,
                            note: assignNote.trim() || undefined,
                          })
                        }
                      >
                        {detail.currentAssignment ? 'Reassign' : 'Assign'}
                      </Button>
                      {canReject && (
                        <Button danger onClick={() => setModalAction('Reject')}>
                          Reject request
                        </Button>
                      )}
                    </Space>
                  </div>
                )}

                {(canStart || canComplete || canCancel) && (
                  <Space wrap>
                    {canStart && (
                      <Button
                        type="primary"
                        icon={<PlayCircleOutlined />}
                        loading={statusMutation.isPending}
                        onClick={() => statusMutation.mutate({ action: 'Start' })}
                      >
                        Start work
                      </Button>
                    )}
                    {canComplete && (
                      <Button
                        type="primary"
                        icon={<CheckCircleOutlined />}
                        onClick={() => setModalAction('Complete')}
                      >
                        Complete
                      </Button>
                    )}
                    {canCancel && (
                      <Button danger onClick={() => setModalAction('Cancel')}>
                        Cancel request
                      </Button>
                    )}
                  </Space>
                )}
              </>
            )}

            {/* Status History Vertical Timeline */}
            <Divider style={{ margin: '4px 0' }} />
            <div>
              <div style={{ fontSize: 13, fontWeight: 600, color: '#0F172A', marginBottom: 14 }}>
                Status history
              </div>
              <Timeline
                items={detail.statusHistory.map((h) => ({
                  color: '#2563EB',
                  children: (
                    <div style={{ paddingBottom: 4 }}>
                      <div style={{ display: 'flex', alignItems: 'center', gap: 8, marginBottom: 2 }}>
                        <StatusTag status={h.toStatus} />
                        <span style={{ fontSize: 12, fontWeight: 500, color: '#0F172A' }}>
                          {h.changedByName}
                        </span>
                      </div>
                      <div className="tabular-nums" style={{ fontSize: 11, color: '#64748B' }}>
                        {formatVnDateTime(h.changedAt)}
                      </div>
                      {h.note && (
                        <div style={{ fontSize: 12, color: '#475569', marginTop: 3 }}>
                          {h.note}
                        </div>
                      )}
                    </div>
                  ),
                }))}
              />
            </div>
          </div>
        ) : null}
      </Drawer>

      <ConfirmModal
        open={modalAction === 'Reject'}
        title="Reject repair request"
        description="A rejected request moves to a final state (Rejected)."
        confirmText="Reject"
        danger
        requireReason
        reasonLabel="Rejection reason (required)"
        reasonPlaceholder="Enter the reason for rejecting this request..."
        loading={statusMutation.isPending}
        onCancel={() => setModalAction(null)}
        onConfirm={(reason) => statusMutation.mutate({ action: 'Reject', note: reason })}
      />

      <ConfirmModal
        open={modalAction === 'Complete'}
        title="Complete repair request"
        description="Record the repair outcome before completing this job (BR-37)."
        confirmText="Complete"
        requireReason
        reasonLabel="Resolution note (required)"
        reasonPlaceholder="Describe the completed work or replaced parts..."
        loading={statusMutation.isPending}
        onCancel={() => setModalAction(null)}
        onConfirm={(reason) =>
          statusMutation.mutate({ action: 'Complete', resolutionNote: reason })
        }
      />

      <ConfirmModal
        open={modalAction === 'Cancel'}
        title="Cancel repair request"
        description="Are you sure you want to cancel this repair request?"
        confirmText="Cancel request"
        danger
        loading={statusMutation.isPending}
        onCancel={() => setModalAction(null)}
        onConfirm={() => statusMutation.mutate({ action: 'Cancel', note: 'Cancelled by resident.' })}
      />
    </>
  );
};
