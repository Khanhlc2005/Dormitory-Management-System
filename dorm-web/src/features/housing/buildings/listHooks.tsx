import { useEffect, useState } from 'react';
import { Alert } from 'antd';
import { ConfirmModal } from '../../../components/common';
import type { PagedResult } from '../../../api/types';
import { errorText, useHousingMutation } from './api';

/** State của một danh sách: search, sort, filter trạng thái, phân trang. Đổi bộ lọc thì về trang 1. */
export function useListState(defaultSort: string, initialStatus?: string) {
  const [state, setState] = useState({
    page: 1,
    pageSize: 10,
    search: '',
    sort: defaultSort,
    status: initialStatus,
  });
  const [sortField, order] = state.sort.split(':') as [string, 'asc' | 'desc'];

  return {
    ...state,
    query: {
      page: state.page,
      pageSize: state.pageSize,
      search: state.search || undefined,
      sort: sortField,
      order,
    },
    setFilter: (patch: Partial<Pick<typeof state, 'search' | 'sort' | 'status'>>) =>
      setState((s) => ({ ...s, ...patch, page: 1 })),
    setPage: (page: number, pageSize: number) => setState((s) => ({ ...s, page, pageSize })),
  };
}

export type ListState = ReturnType<typeof useListState>;

/** Xóa dòng cuối của trang cuối thì lùi về trang còn dữ liệu. */
export function useClampPage(list: ListState, data?: PagedResult<unknown>) {
  const { page, pageSize, setPage } = list;
  const lastPage = data && data.items.length === 0 && data.totalCount > 0 ? Math.ceil(data.totalCount / pageSize) : undefined;
  useEffect(() => {
    if (lastPage && lastPage < page) setPage(lastPage, pageSize);
  }, [lastPage, page, pageSize, setPage]);
}

interface DeleteTarget {
  title: string;
  description: string;
  run: () => Promise<unknown>;
}

/** Xóa có xác nhận; lỗi 409 hiện ngay trên danh sách kèm mã rule. */
export function useConfirmDelete() {
  const [target, setTarget] = useState<DeleteTarget>();
  const mutation = useHousingMutation((run: DeleteTarget['run']) => run());

  return {
    ask: (next: DeleteTarget) => {
      mutation.reset();
      setTarget(next);
    },
    alert: mutation.isError && (
      <Alert
        type="error"
        showIcon
        closable={{ onClose: () => mutation.reset() }}
        title={errorText(mutation.error)}
        style={{ width: '100%' }}
      />
    ),
    modal: (
      <ConfirmModal
        open={Boolean(target)}
        title={target?.title ?? ''}
        description={target?.description}
        confirmText="Delete"
        cancelText="Cancel"
        danger
        loading={mutation.isPending}
        onConfirm={() => {
          if (target) mutation.mutate(target.run, { onSettled: () => setTarget(undefined) });
        }}
        onCancel={() => setTarget(undefined)}
      />
    ),
  };
}
