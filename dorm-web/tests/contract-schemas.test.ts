import assert from 'node:assert/strict';
import { test } from 'node:test';
import { addMonths, periodSchema, terminateSchema } from '../src/features/housing/contracts/schemas.ts';

const period = (startDate: string, endDate: string) => periodSchema.safeParse({ startDate, endDate }).success;

test('BR13 addMonths clamps to the end of the month like DateOnly.AddMonths', () => {
  assert.equal(addMonths('2026-06-01', 12), '2027-06-01');
  assert.equal(addMonths('2028-02-29', 12), '2029-02-28');
  assert.equal(addMonths('2026-01-31', 1), '2026-02-28');
});

test('BR13 end date must be after start date and at most 12 months later', () => {
  assert.equal(period('2026-06-01', '2027-06-01'), true);
  assert.equal(period('2026-06-01', '2027-06-02'), false);
  assert.equal(period('2026-06-01', '2026-06-01'), false);
  assert.equal(period('2026-06-01', '2026-05-31'), false);
  assert.equal(period('', '2026-06-30'), false);
});

test('BR15 termination date stays inside the contract and needs a reason', () => {
  const schema = terminateSchema('2026-06-01', '2027-05-31');
  const ok = (terminatedAt: string, reason: string) => schema.safeParse({ terminatedAt, reason }).success;
  assert.equal(ok('2026-06-01', 'x'), true);
  assert.equal(ok('2027-05-31', 'x'), true);
  assert.equal(ok('2026-05-31', 'x'), false);
  assert.equal(ok('2027-06-01', 'x'), false);
  assert.equal(ok('2026-07-01', '   '), false);
});
