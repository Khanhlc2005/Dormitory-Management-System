import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Button, Tag } from 'antd';
import { useSearchParams } from 'react-router-dom';
import { ListPage } from '../../../components/common';
import { ListFilters } from '../buildings/listControls';
import { useClampPage, useListState } from '../buildings/listHooks';
import { contractApi, type Contract } from './api';
import { contractColumns } from './columns';
import { ContractWizard } from './ContractWizard';
import { ResidentSelect } from './ResidentSelect';
import { TerminateContractModal } from './TerminateContractModal';

const STATUSES = ['Active', 'Terminated', 'Expired'];

const toId = (value: string | null) => (value && /^[1-9]\d{0,8}$/.test(value) ? Number(value) : undefined);

interface ContractListProps {
  canWrite: boolean;
  tabs: React.ReactNode;
}

/** Drill-down: ?residentId=, ?roomId=, ?status=. Không có nút sửa ngày (BR-16). */
export function ContractList({ canWrite, tabs }: ContractListProps) {
  const [params, setParams] = useSearchParams();
  const residentId = toId(params.get('residentId'));
  const roomId = toId(params.get('roomId'));
  const list = useListState('startDate:desc', STATUSES.find((s) => s === params.get('status')));
  const query = { ...list.query, status: list.status, residentId, roomId };
  const { data, isLoading, isError, error, refetch } = useQuery({
    queryKey: ['housing', 'contracts', query],
    queryFn: () => contractApi.list(query),
  });
  useClampPage(list, data);

  const [creating, setCreating] = useState(false);
  const [terminating, setTerminating] = useState<Contract>();

  const setUrlFilter = (name: string, value?: number) => {
    const next = new URLSearchParams(params);
    if (value) next.set(name, String(value));
    else next.delete(name);
    setParams(next, { replace: true });
    list.setPage(1, list.pageSize);
  };

  return (
    <>
      <ListPage<Contract>
        header={{
          eyebrow: 'HOUSING',
          title: 'Residents & contracts',
          subtitle: 'Manage room rental contracts.',
          actions: canWrite && (
            <Button type="primary" onClick={() => setCreating(true)}>
              New contract
            </Button>
          ),
        }}
        filters={
          <>
            {tabs}
            <ListFilters
              list={list}
              searchPlaceholder="Name, student code or room"
              statuses={STATUSES}
              sorts={[
                { value: 'startDate:desc', label: 'Latest start first' },
                { value: 'startDate:asc', label: 'Earliest start first' },
                { value: 'endDate:asc', label: 'Ending soonest' },
                { value: 'residentName:asc', label: 'Resident A → Z' },
              ]}
            />
            <ResidentSelect
              placeholder="All residents"
              value={residentId}
              onChange={(resident) => setUrlFilter('residentId', resident?.id)}
              style={{ width: 260 }}
            />
            {roomId && (
              <Tag closable onClose={() => setUrlFilter('roomId')}>
                Room: {data?.items[0]?.roomNumber ?? `#${roomId}`}
              </Tag>
            )}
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
        emptyTitle="No contracts found"
        columns={[
          { title: 'Resident', dataIndex: 'residentName' },
          ...contractColumns,
          ...(canWrite
            ? [
                {
                  title: 'Actions',
                  render: (_: unknown, contract: Contract) =>
                    contract.displayStatus === 'Active' && (
                      <Button size="small" danger onClick={() => setTerminating(contract)}>
                        Terminate
                      </Button>
                    ),
                },
              ]
            : []),
        ]}
      />
      {creating && <ContractWizard onClose={() => setCreating(false)} />}
      {terminating && <TerminateContractModal contract={terminating} onClose={() => setTerminating(undefined)} />}
    </>
  );
}
