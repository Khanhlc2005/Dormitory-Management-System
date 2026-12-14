import { EntityFormModal } from '../buildings/EntityFormModal';
import { useHousingMutation } from '../buildings/api';
import { profileSchema, type ProfileValues } from '../auth/registerSchema';
import { residentApi, type Resident } from './api';

/** Sửa hồ sơ; không gửi status nên không đổi trạng thái. */
export function ResidentFormModal({ resident, onClose }: { resident: Resident; onClose: () => void }) {
  const save = useHousingMutation((values: ProfileValues) => residentApi.update(resident.id, values));

  return (
    <EntityFormModal<ProfileValues>
      title={`Edit resident ${resident.studentCode}`}
      schema={profileSchema}
      initialValues={{
        fullName: resident.fullName,
        dateOfBirth: resident.dateOfBirth,
        phone: resident.phone,
        email: resident.email,
      }}
      fields={[
        { name: 'fullName', label: 'Full name' },
        { name: 'dateOfBirth', label: 'Date of birth', kind: 'date' },
        { name: 'phone', label: 'Phone' },
        { name: 'email', label: 'Email', hint: 'The email is also your sign-in name.' },
      ]}
      onSubmit={save.mutateAsync}
      onClose={onClose}
    />
  );
}
