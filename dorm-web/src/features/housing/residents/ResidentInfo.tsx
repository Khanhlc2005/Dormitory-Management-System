import { Descriptions } from 'antd';
import { StatusTag } from '../../../components/common';
import type { Resident } from './api';

const dateTime = new Intl.DateTimeFormat('vi-VN', {
  dateStyle: 'short',
  timeStyle: 'short',
  timeZone: 'Asia/Ho_Chi_Minh',
});

export function ResidentInfo({ resident }: { resident: Resident }) {
  return (
    <Descriptions
      column={1}
      size="small"
      bordered
      items={[
        { key: 'code', label: 'Student code', children: resident.studentCode },
        { key: 'name', label: 'Full name', children: resident.fullName },
        { key: 'dob', label: 'Date of birth', children: resident.dateOfBirth },
        { key: 'phone', label: 'Phone', children: resident.phone },
        { key: 'email', label: 'Email', children: resident.email },
        { key: 'status', label: 'Status', children: <StatusTag status={resident.status} /> },
        ...(resident.reviewedAt
          ? [{ key: 'reviewedAt', label: 'Reviewed at', children: dateTime.format(new Date(resident.reviewedAt)) }]
          : []),
        ...(resident.reviewNote ? [{ key: 'note', label: 'Review note', children: resident.reviewNote }] : []),
      ]}
    />
  );
}
