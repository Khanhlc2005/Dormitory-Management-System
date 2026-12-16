import { useQuery } from '@tanstack/react-query';
import { ListPage } from '../../../components/common';
import { useClampPage, useListState } from '../buildings/listHooks';
import { contractApi, type Contract } from './api';
import { contractColumns } from './columns';

/** Resident chỉ xem; server chỉ trả hợp đồng của chính người đó. */
export function MyContracts() {
  const list = useListState('startDate:desc');
  const { data, isLoading, isError, error, refetch } = useQuery({
    queryKey: ['housing', 'my-contracts', list.query],
    queryFn: () => contractApi.list(list.query),
  });
  useClampPage(list, data);

  return (
    <ListPage<Contract>
      header={{ eyebrow: 'MY ACCOUNT', title: 'My contracts', subtitle: 'Your room rental contracts.' }}
      rowKey="id"
      data={data}
      isLoading={isLoading}
      isError={isError}
      error={error}
      onRetry={() => void refetch()}
      page={list.page}
      pageSize={list.pageSize}
      onPageChange={list.setPage}
      emptyTitle="No contracts yet"
      columns={contractColumns}
    />
  );
}
