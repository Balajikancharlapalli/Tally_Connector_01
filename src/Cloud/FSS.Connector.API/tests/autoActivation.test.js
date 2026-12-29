import test from 'node:test';
import assert from 'node:assert/strict';
import { MySqlOnboardingStore } from '../src/services/mysqlOnboardingStore.js';

function makeMockPool({ activationRow, licenceRows = [], affectedRows = 1 }) {
  const queries = [];
  const conn = {
    async beginTransaction() {},
    async commit() {},
    async rollback() {},
    release() {},
    async query(sql, params) {
      queries.push({ sql, params });
      if (sql.includes('FROM customer_activations ca')) {
        return [activationRow ? [activationRow] : []];
      }
      if (sql.includes('FROM licences')) {
        return [licenceRows];
      }
      if (sql.includes('UPDATE customer_activations')) {
        return [{ affectedRows }];
      }
      return [{ affectedRows: 1 }];
    }
  };
  return {
    queries,
    pool: { getConnection: async () => conn }
  };
}

const future = new Date(Date.now() + 60_000).toISOString();
const past = new Date(Date.now() - 60_000).toISOString();

test('AutoActivation: PENDING customer activates automatically without admin approval', async () => {
  const { pool, queries } = makeMockPool({
    activationRow: {
      act_id: 10, customer_id: 42, activation_hash: 'hash123',
      stage: 'AWAITING_INITIAL_ACTIVATION', expires_at: future,
      cust_status: 'PENDING', desktop_enabled: 1
    }
  });
  const store = new MySqlOnboardingStore(pool);
  const res = await store.consumeActivationKey({ serialNumber: 'FSS-SN-1', activationHash: 'hash123' });
  assert.equal(res.ok, true);
  assert.ok(queries.some((q) => q.sql.includes("UPDATE customers SET status = 'APPROVED'")));
  assert.ok(queries.some((q) => q.sql.includes('INSERT INTO licences')));
});

test('AutoActivation: rejects invalid serial number', async () => {
  const { pool } = makeMockPool({ activationRow: null });
  const store = new MySqlOnboardingStore(pool);
  const res = await store.consumeActivationKey({ serialNumber: 'MISSING', activationHash: 'hash123' });
  assert.equal(res.ok, false);
  assert.equal(res.status, 404);
});

test('AutoActivation: rejects invalid activation key', async () => {
  const { pool } = makeMockPool({
    activationRow: {
      act_id: 10, customer_id: 42, activation_hash: 'hash123',
      stage: 'AWAITING_INITIAL_ACTIVATION', expires_at: future,
      cust_status: 'PENDING', desktop_enabled: 1
    }
  });
  const store = new MySqlOnboardingStore(pool);
  const res = await store.consumeActivationKey({ serialNumber: 'FSS-SN-1', activationHash: 'wrong' });
  assert.equal(res.ok, false);
  assert.equal(res.status, 401);
});

test('AutoActivation: allows unverified key regardless of expires_at until verified', async () => {
  const { pool } = makeMockPool({
    activationRow: {
      act_id: 10, customer_id: 42, activation_hash: 'hash123',
      stage: 'AWAITING_INITIAL_ACTIVATION', expires_at: past,
      cust_status: 'PENDING', desktop_enabled: 1
    }
  });
  const store = new MySqlOnboardingStore(pool);
  const res = await store.consumeActivationKey({ serialNumber: 'FSS-SN-1', activationHash: 'hash123' });
  assert.equal(res.ok, true);
});

test('AutoActivation: blocks suspended customer', async () => {
  const { pool } = makeMockPool({
    activationRow: {
      act_id: 10, customer_id: 42, activation_hash: 'hash123',
      stage: 'AWAITING_INITIAL_ACTIVATION', expires_at: future,
      cust_status: 'SUSPENDED', desktop_enabled: 1
    }
  });
  const store = new MySqlOnboardingStore(pool);
  const res = await store.consumeActivationKey({ serialNumber: 'FSS-SN-1', activationHash: 'hash123' });
  assert.equal(res.ok, false);
  assert.equal(res.status, 403);
  assert.equal(res.error, 'CUSTOMER_SUSPENDED');
});

test('AutoActivation: blocks suspended or revoked licence', async () => {
  const { pool } = makeMockPool({
    activationRow: {
      act_id: 10, customer_id: 42, activation_hash: 'hash123',
      stage: 'AWAITING_INITIAL_ACTIVATION', expires_at: future,
      cust_status: 'PENDING', desktop_enabled: 1
    },
    licenceRows: [{ id: 1, status: 'REVOKED', expires_at: future }]
  });
  const store = new MySqlOnboardingStore(pool);
  const res = await store.consumeActivationKey({ serialNumber: 'FSS-SN-1', activationHash: 'hash123' });
  assert.equal(res.ok, false);
  assert.equal(res.status, 403);
  assert.equal(res.error, 'LICENCE_SUSPENDED_OR_REVOKED');
});

test('AutoActivation: blocks disabled Desktop access', async () => {
  const { pool } = makeMockPool({
    activationRow: {
      act_id: 10, customer_id: 42, activation_hash: 'hash123',
      stage: 'AWAITING_INITIAL_ACTIVATION', expires_at: future,
      cust_status: 'PENDING', desktop_enabled: 0
    }
  });
  const store = new MySqlOnboardingStore(pool);
  const res = await store.consumeActivationKey({ serialNumber: 'FSS-SN-1', activationHash: 'hash123' });
  assert.equal(res.ok, false);
  assert.equal(res.status, 403);
  assert.equal(res.error, 'DESKTOP_ACCESS_DISABLED');
});

test('AutoActivation: prevents duplicate activation', async () => {
  const { pool } = makeMockPool({
    activationRow: {
      act_id: 10, customer_id: 42, activation_hash: 'hash123',
      stage: 'ACTIVATED', expires_at: future,
      cust_status: 'APPROVED', desktop_enabled: 1
    }
  });
  const store = new MySqlOnboardingStore(pool);
  const res = await store.consumeActivationKey({ serialNumber: 'FSS-SN-1', activationHash: 'hash123' });
  assert.equal(res.ok, false);
  assert.equal(res.status, 409);
  assert.equal(res.error, 'ACTIVATION_KEY_ALREADY_USED');
});
