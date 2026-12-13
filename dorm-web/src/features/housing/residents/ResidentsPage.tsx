import { Segmented } from 'antd';
import { useSearchParams } from 'react-router-dom';
import { useAuth } from '../../../auth/AuthContext';
import { ROLES } from '../../../auth/roles';
import { EmptyState } from '../../../components/common';
import { PageHeader } from '../../../layouts/PageHeader';
import { MyProfile } from './MyProfile';
import { ResidentList } from './ResidentList';

/** /residents (tab Residents, mặc định) và /residents?tab=contracts; drill-down ?status=. */
export function ResidentsPage() {
  const { user } = useAuth();
  const [search, setSearch] = useSearchParams();

  if (user?.role === ROLES.Resident) return <MyProfile />;

  const tab = search.get('tab') === 'contracts' ? 'contracts' : 'residents';
  const tabs = (
    <Segmented
      value={tab}
      options={[
        { label: 'Residents', value: 'residents' },
        { label: 'Contracts', value: 'contracts' },
      ]}
      onChange={(value) => setSearch(value === 'contracts' ? { tab: 'contracts' } : {})}
    />
  );

  if (tab === 'contracts') {
    return (
      <div>
        <PageHeader eyebrow="HOUSING" title="Residents & contracts" subtitle="Quản lý hợp đồng thuê giường." />
        <div style={{ marginBottom: 16 }}>{tabs}</div>
        {/* TODO(M1 Phase 07): tab Contracts. */}
        <EmptyState title="Contracts are not available yet" description="Chức năng hợp đồng sẽ có ở giai đoạn sau." />
      </div>
    );
  }

  return (
    <ResidentList
      canWrite={user?.role === ROLES.DormitoryAdmin}
      initialStatus={search.get('status') ?? undefined}
      tabs={tabs}
    />
  );
}
