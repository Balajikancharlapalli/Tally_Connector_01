import test from 'node:test';
import assert from 'node:assert/strict';
import http from 'node:http';
import { shouldAllowPublicKeyRetrieval } from '../src/db/pool.js';
import { createApp } from '../src/app.js';
import { signAccessToken } from '../src/middleware/auth.js';

test('pool: shouldAllowPublicKeyRetrieval respects DB_ALLOW_PUBLIC_KEY_RETRIEVAL and loopback', () => {
  assert.equal(shouldAllowPublicKeyRetrieval('fss-tally-mysql', undefined), false);
  assert.equal(shouldAllowPublicKeyRetrieval('fss-tally-mysql', 'false'), false);
  assert.equal(shouldAllowPublicKeyRetrieval('fss-tally-mysql', 'true'), true);
  assert.equal(shouldAllowPublicKeyRetrieval('127.0.0.1', undefined), true);
  assert.equal(shouldAllowPublicKeyRetrieval('localhost', undefined), true);
});

test('sessions/me: validates active, suspended, disabled desktop, and unauthenticated requests', async () => {
  const customers = new Map([
    [1, { id: 1, status: 'APPROVED', desktopEnabled: true }],
    [2, { id: 2, status: 'SUSPENDED', desktopEnabled: true }],
    [3, { id: 3, status: 'APPROVED', desktopEnabled: false }]
  ]);
  const app = createApp({
    dbPool: { query: async () => [[{ 1: 1 }]] },
    licensingStore: { getCustomer: async (id) => customers.get(id) || null }
  });
  const server = http.createServer(app);
  await new Promise((r) => server.listen(0, '127.0.0.1', r));
  const { port } = server.address();
  const baseUrl = `http://127.0.0.1:${port}`;
  try {
    const r401 = await fetch(`${baseUrl}/v1/sessions/me`);
    assert.equal(r401.status, 401);

    const t1 = signAccessToken({ userId: 10, customerId: 1, role: 'CUSTOMER_ADMIN', email: 'a@b.com' });
    const r200 = await fetch(`${baseUrl}/v1/sessions/me`, { headers: { Authorization: `Bearer ${t1}` } });
    assert.equal(r200.status, 200);

    const t2 = signAccessToken({ userId: 11, customerId: 2, role: 'CUSTOMER_ADMIN', email: 'b@b.com' });
    const rSusp = await fetch(`${baseUrl}/v1/sessions/me`, { headers: { Authorization: `Bearer ${t2}` } });
    assert.equal(rSusp.status, 403);

    const t3 = signAccessToken({ userId: 12, customerId: 3, role: 'CUSTOMER_ADMIN', email: 'c@b.com' });
    const rDis = await fetch(`${baseUrl}/v1/sessions/me`, { headers: { Authorization: `Bearer ${t3}` } });
    assert.equal(rDis.status, 403);

    const tMissing = signAccessToken({ userId: 99, customerId: 999, role: 'CUSTOMER_ADMIN', email: 'missing@b.com' });
    const rMissing = await fetch(`${baseUrl}/v1/sessions/me`, { headers: { Authorization: `Bearer ${tMissing}` } });
    assert.equal(rMissing.status, 200);
  } finally {
    server.close();
  }
});
