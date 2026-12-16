import { useState } from 'react';
import { Alert, Form, Input, Modal } from 'antd';
import { errorText, useHousingMutation } from '../buildings/api';
import { contractApi, type Contract } from './api';
import { terminateSchema } from './schemas';

const todayInVietnam = () => new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Ho_Chi_Minh' }).format(new Date());

/** BR-15. Chỉ mount khi đang mở nên state tự reset. */
export function TerminateContractModal({ contract, onClose }: { contract: Contract; onClose: () => void }) {
  const start = contract.startDate!;
  const end = contract.endDate!;
  const today = todayInVietnam();
  const [terminatedAt, setTerminatedAt] = useState(today < start ? start : today > end ? end : today);
  const [reason, setReason] = useState('');
  const [submitted, setSubmitted] = useState(false);

  const result = terminateSchema(start, end).safeParse({ terminatedAt, reason });
  const fieldError = (field: string) =>
    submitted ? result.error?.issues.find((i) => i.path[0] === field)?.message : undefined;

  const terminate = useHousingMutation(() =>
    contractApi.terminate(contract.id!, { terminatedAt, reason: reason.trim() }),
  );

  return (
    <Modal
      open
      title={`Terminate contract of ${contract.residentName}`}
      okText="Terminate"
      okButtonProps={{ danger: true }}
      confirmLoading={terminate.isPending}
      onCancel={onClose}
      onOk={() => {
        setSubmitted(true);
        if (result.success) terminate.mutate(undefined, { onSuccess: onClose });
      }}
    >
      <Alert
        type="warning"
        showIcon
        title={`The place in room ${contract.roomNumber} becomes free from the day after the termination date.`}
        style={{ marginBottom: 16 }}
      />
      {terminate.isError && <Alert type="error" showIcon title={errorText(terminate.error)} style={{ marginBottom: 16 }} />}
      <Form layout="vertical">
        <Form.Item
          label="Termination date"
          htmlFor="terminatedAt"
          validateStatus={fieldError('terminatedAt') ? 'error' : undefined}
          help={fieldError('terminatedAt')}
        >
          <Input id="terminatedAt" type="date" min={start} max={end} value={terminatedAt} onChange={(e) => setTerminatedAt(e.target.value)} />
        </Form.Item>
        <Form.Item
          label="Reason"
          htmlFor="reason"
          validateStatus={fieldError('reason') ? 'error' : undefined}
          help={fieldError('reason')}
        >
          <Input.TextArea id="reason" rows={3} maxLength={1000} value={reason} onChange={(e) => setReason(e.target.value)} />
        </Form.Item>
      </Form>
    </Modal>
  );
}
