import { useQuery } from '@tanstack/react-query';
import { Link } from 'react-router-dom';
import { ListPage } from '../../../components/common';
import { useClampPage, useListState } from '../buildings/listHooks';
import { contractApi, type Contract } from './api';
import { contractColumns } from './columns';

/** Chi tiết phòng (drill-down): hợp đồng của các giường trong phòng, GET /api/contracts?roomId=. */
export function RoomContracts({ roomId }: { roomId: number }) {
  const list = useListState('startDate:desc');
  const query = { ...list.query, roomId };
  const { data, isLoading, isError, error, refetch } = useQuery({
    queryKey: ['housing', 'room-contracts', query],
    queryFn: () => contractApi.list(query),
  });
  useClampPage(list, data);

  return (
    <ListPage<Contract>
      header={{ eyebrow: 'ROOM', title: 'Contracts in this room' }}
      rowKey="id"
      data={data}
      isLoading={isLoading}
      isError={isError}
      error={error}
      onRetry={() => void refetch()}
      page={list.page}
      pageSize={list.pageSize}
      onPageChange={list.setPage}
      emptyTitle="No contracts for this room"
      columns={[
        {
          title: 'Resident',
          render: (_, c) => <Link to={`/residents?tab=contracts&residentId=${c.residentId}`}>{c.residentName}</Link>,
        },
        ...contractColumns,
      ]}
    />
  );
}
