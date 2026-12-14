import React, { useEffect, useState } from 'react';
import { Input, Modal, Typography } from 'antd';

export interface ConfirmModalProps {
  open: boolean;
  title: string;
  description?: string;
  confirmText?: string;
  cancelText?: string;
  danger?: boolean;
  requireReason?: boolean;
  reasonLabel?: string;
  reasonPlaceholder?: string;
  loading?: boolean;
  onConfirm: (reason?: string) => void | Promise<void>;
  onCancel: () => void;
}

export const ConfirmModal: React.FC<ConfirmModalProps> = ({
  open,
  title,
  description,
  confirmText = 'Confirm',
  cancelText = 'Cancel',
  danger = false,
  requireReason = false,
  reasonLabel = 'Reason (required)',
  reasonPlaceholder = 'Enter a detailed reason...',
  loading = false,
  onConfirm,
  onCancel,
}) => {
  const [reason, setReason] = useState('');
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (open) {
      setReason('');
      setError(null);
    }
  }, [open]);

  const handleOk = async () => {
    const trimmed = reason.trim();
    if (requireReason && !trimmed) {
      setError('Please enter a reason before you continue.');
      return;
    }
    setError(null);
    await onConfirm(requireReason ? trimmed : undefined);
  };

  return (
    <Modal
      open={open}
      title={title}
      okText={confirmText}
      cancelText={cancelText}
      okButtonProps={{ danger, loading }}
      onOk={handleOk}
      onCancel={onCancel}
      destroyOnHidden
    >
      {description && (
        <Typography.Paragraph style={{ color: '#475569', marginBottom: requireReason ? 12 : 0 }}>
          {description}
        </Typography.Paragraph>
      )}
      {requireReason && (
        <div>
          <label style={{ display: 'block', fontSize: 13, fontWeight: 500, marginBottom: 6 }}>
            {reasonLabel}
          </label>
          <Input.TextArea
            rows={3}
            maxLength={1000}
            showCount
            style={{ marginBottom: 24 }}
            value={reason}
            placeholder={reasonPlaceholder}
            onChange={(e) => {
              setReason(e.target.value);
              if (error) setError(null);
            }}
            status={error ? 'error' : undefined}
          />
          {error && (
            <div style={{ color: '#DC2626', fontSize: 12, marginTop: 2 }}>{error}</div>
          )}
        </div>
      )}
    </Modal>
  );
};
