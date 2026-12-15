import { Segmented } from 'antd';
import { useSearchParams } from 'react-router-dom';
import { useAuth } from '../../../auth/AuthContext';
import { ROLES } from '../../../auth/roles';
import { ContractList } from '../contracts/ContractList';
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
    return <ContractList canWrite={user?.role === ROLES.DormitoryAdmin} tabs={tabs} />;
  }

  return (
    <ResidentList
      canWrite={user?.role === ROLES.DormitoryAdmin}
      initialStatus={search.get('status') ?? undefined}
      tabs={tabs}
    />
  );
}
