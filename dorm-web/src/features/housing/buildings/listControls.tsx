import { DeleteOutlined, EditOutlined } from '@ant-design/icons';
import { Button, Input, Select, Space, Tooltip } from 'antd';
import type { ListState } from './listHooks';

interface ListFiltersProps {
  list: ListState;
  searchPlaceholder: string;
  statuses: string[];
  sorts: { value: string; label: string }[];
}

export function ListFilters({ list, searchPlaceholder, statuses, sorts }: ListFiltersProps) {
  return (
    <Space wrap>
      <Input.Search
        allowClear
        maxLength={100}
        defaultValue={list.search}
        placeholder={searchPlaceholder}
        onSearch={(value) => list.setFilter({ search: value.trim() })}
        style={{ width: 260 }}
      />
      <Select
        allowClear
        placeholder="All statuses"
        aria-label="Status"
        value={list.status}
        onChange={(status) => list.setFilter({ status })}
        options={statuses.map((value) => ({ value, label: value }))}
        style={{ width: 160 }}
      />
      <Select
        aria-label="Sort"
        value={list.sort}
        onChange={(sort) => list.setFilter({ sort })}
        options={sorts}
        style={{ width: 200 }}
      />
    </Space>
  );
}

interface RowActionsProps {
  name: string;
  onEdit: () => void;
  onDelete: () => void;
  deleteDisabledReason?: string;
}

export function RowActions({ name, onEdit, onDelete, deleteDisabledReason }: RowActionsProps) {
  return (
    // Chặn click lan lên dòng (click dòng là mở cấp dưới).
    <Space onClick={(event) => event.stopPropagation()}>
      <Button size="small" icon={<EditOutlined />} aria-label={`Edit ${name}`} onClick={onEdit} />
      <Tooltip title={deleteDisabledReason}>
        <Button
          size="small"
          danger
          icon={<DeleteOutlined />}
          aria-label={`Delete ${name}`}
          disabled={Boolean(deleteDisabledReason)}
          onClick={onDelete}
        />
      </Tooltip>
    </Space>
  );
}
