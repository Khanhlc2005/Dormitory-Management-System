import assert from 'node:assert/strict';
import { test } from 'node:test';
import { identityChanged } from '../src/auth/session.ts';

const admin = { id: 1, role: 'DormitoryAdmin' as const };

test('identityChanged is true only when the user or role differs', () => {
  assert.equal(identityChanged(admin, { ...admin }), false);
  assert.equal(identityChanged(null, null), false);
  assert.equal(identityChanged(admin, { id: 3, role: 'MaintenanceStaff' }), true);
  assert.equal(identityChanged(admin, { id: 1, role: 'Manager' }), true);
  assert.equal(identityChanged(admin, null), true);
  assert.equal(identityChanged(null, admin), true);
});
