import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Select } from 'antd';
import { residentApi, type Resident } from '../residents/api';

interface ResidentSelectProps {
  value?: number;
  onChange: (resident?: Resident) => void;
  /** Chỉ liệt kê hồ sơ ở trạng thái này (BR-09: Approved khi tạo hợp đồng). */
  status?: string;
  placeholder: string;
  style?: React.CSSProperties;
}

/** Tìm cư dân ở server theo tên, mã SV, email. */
export function ResidentSelect({ value, onChange, status, placeholder, style }: ResidentSelectProps) {
  const [search, setSearch] = useState('');
  const { data, isFetching } = useQuery({
    queryKey: ['housing', 'resident-options', status, search],
    queryFn: () => residentApi.list({ status, search: search || undefined, pageSize: 20, sort: 'fullName', order: 'asc' }),
  });
  // Giá trị đến từ URL có thể không nằm trong trang đang tải.
  const missing = value !== undefined && data !== undefined && !data.items.some((r) => r.id === value);
  const { data: selected } = useQuery({
    queryKey: ['housing', 'resident', value],
    queryFn: () => residentApi.get(value!),
    enabled: missing,
  });
  const residents = [...(missing && selected ? [selected] : []), ...(data?.items ?? [])];

  return (
    <Select
      allowClear
      showSearch={{ filterOption: false, onSearch: setSearch }}
      loading={isFetching}
      placeholder={placeholder}
      aria-label={placeholder}
      value={value}
      onChange={(id?: number) => onChange(residents.find((r) => r.id === id))}
      options={residents.map((r) => ({ value: r.id, label: `${r.fullName} (${r.studentCode})` }))}
      style={style}
    />
  );
}
