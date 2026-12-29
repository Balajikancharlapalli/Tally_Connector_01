import test from 'node:test';
import assert from 'node:assert/strict';
import { checkCentralDatabase } from '../src/app.js';

test('checkCentralDatabase returns true when SELECT 1 succeeds', async () => {
  const mockPool = { query: async () => [[{ 1: 1 }]] };
  const ok = await checkCentralDatabase(mockPool, 500);
  assert.equal(ok, true);
});

test('checkCentralDatabase returns false when database is unavailable', async () => {
  const mockPool = { query: async () => { throw new Error('ECONNREFUSED'); } };
  const ok = await checkCentralDatabase(mockPool, 500);
  assert.equal(ok, false);
});

test('checkCentralDatabase returns false on connection timeout', async () => {
  const mockPool = { query: () => new Promise(() => {}) };
  const ok = await checkCentralDatabase(mockPool, 50);
  assert.equal(ok, false);
});
