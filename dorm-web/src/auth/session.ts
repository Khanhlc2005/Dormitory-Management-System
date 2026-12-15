import type { UserInfoDto } from '../api/types';

type Identity = Pick<UserInfoDto, 'id' | 'role'> | null | undefined;

export function identityChanged(prev: Identity, next: Identity): boolean {
  return prev?.id !== next?.id || prev?.role !== next?.role;
}
