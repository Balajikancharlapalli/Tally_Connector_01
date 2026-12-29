import test from 'node:test';
import assert from 'node:assert/strict';
import crypto from 'node:crypto';
import http from 'node:http';
import { createCustomerDataApp, verifyAdminJwt } from '../src/app.js';

function createMockPool({ failDb = false } = {}) {
  const queries = [];
  const conn = {
    async beginTransaction() {},
    async commit() {},
    async rollback() {},
    release() {},
    async query(sql, params) {
      if (failDb) throw new Error('DB_DOWN');
      queries.push({ sql, params });
      if (sql.includes('SELECT id FROM tally_companies')) return [[{ id: 1 }]];
      if (sql.includes('FROM export_queue')) return [[{ id: 10, companyId: 1, integrationId: 'INT-1', recordType: 'VOUCHER', payload: { amount: 100 } }]];
      return [{ insertId: 1, affectedRows: 1 }];
    }
  };
  return {
    queries,
    pool: {
      async query(sql, params) {
        if (failDb) throw new Error('DB_DOWN');
        queries.push({ sql, params });
        if (sql === 'SELECT 1') return [[{ 1: 1 }]];
        return [{ insertId: 1, affectedRows: 1 }];
      },
      async getConnection() {
        if (failDb) throw new Error('DB_DOWN');
        return conn;
      }
    }
  };
}

async function startServer(app) {
  const server = http.createServer(app);
  await new Promise((resolve) => server.listen(0, '127.0.0.1', resolve));
  const { port } = server.address();
  return { server, baseUrl: `http://127.0.0.1:${port}` };
}

test('CustomerDataAPI: rejects missing or invalid API key with 401', async () => {
  const { pool } = createMockPool();
  const app = createCustomerDataApp({ pool, apiKey: 'valid-secret-key', allowedTenantId: 'tenant-1' });
  const { server, baseUrl } = await startServer(app);
  try {
    const r1 = await fetch(`${baseUrl}/health`);
    assert.equal(r1.status, 401);
    const r2 = await fetch(`${baseUrl}/v1/sync/status`, { headers: { 'X-API-Key': 'wrong' } });
    assert.equal(r2.status, 401);
  } finally {
    server.close();
  }
});

test('CustomerDataAPI: enforces tenant isolation', async () => {
  const { pool } = createMockPool();
  const app = createCustomerDataApp({ pool, apiKey: 'valid-secret-key', allowedTenantId: 'tenant-1' });
  const { server, baseUrl } = await startServer(app);
  try {
    const r = await fetch(`${baseUrl}/v1/sync/status`, {
      headers: { Authorization: 'Bearer valid-secret-key', 'X-Tenant-Id': 'tenant-other' }
    });
    assert.equal(r.status, 403);
  } finally {
    server.close();
  }
});

test('CustomerDataAPI: /health, /v1/sync/status, push, pull, acknowledge, and failures work', async () => {
  const { pool } = createMockPool();
  const app = createCustomerDataApp({ pool, apiKey: 'valid-secret-key', allowedTenantId: 'tenant-1' });
  const { server, baseUrl } = await startServer(app);
  const headers = { 'Content-Type': 'application/json', 'X-API-Key': 'valid-secret-key', 'X-Tenant-Id': 'tenant-1' };
  try {
    const health = await fetch(`${baseUrl}/health`, { headers });
    assert.equal(health.status, 200);
    const status = await fetch(`${baseUrl}/v1/sync/status`, { headers });
    assert.equal(status.status, 200);
    const masters = await fetch(`${baseUrl}/v1/sync/push/masters`, {
      method: 'POST', headers, body: JSON.stringify({ companyName: 'TestCo', bundle: { ledgers: [{ name: 'Cash' }] } })
    });
    assert.equal(masters.status, 200);
    const vouchers = await fetch(`${baseUrl}/v1/sync/push/vouchers`, {
      method: 'POST', headers, body: JSON.stringify({ companyName: 'TestCo', vouchers: [{ voucherNumber: '1', date: '2026-12-01', amount: 100 }] })
    });
    assert.equal(vouchers.status, 200);
    const reports = await fetch(`${baseUrl}/v1/sync/push/reports`, {
      method: 'POST', headers, body: JSON.stringify({ companyName: 'TestCo', reportName: 'TrialBalance' })
    });
    assert.equal(reports.status, 200);
    const pull = await fetch(`${baseUrl}/v1/sync/pull/vouchers`, { headers });
    assert.equal(pull.status, 200);
    const ack = await fetch(`${baseUrl}/v1/sync/acknowledge`, {
      method: 'POST', headers, body: JSON.stringify({ integrationIds: ['INT-1'], status: 'EXPORTED' })
    });
    assert.equal(ack.status, 200);
    const fail = await fetch(`${baseUrl}/v1/sync/failures`, {
      method: 'POST', headers, body: JSON.stringify({ errorCode: 'E1', message: 'Test failure' })
    });
    assert.equal(fail.status, 200);
  } finally {
    server.close();
  }
});

test('CustomerDataAPI: returns 503 on DB failure and 400 on malformed request', async () => {
  const { pool } = createMockPool({ failDb: true });
  const app = createCustomerDataApp({ pool, apiKey: 'valid-secret-key' });
  const { server, baseUrl } = await startServer(app);
  const headers = { 'Content-Type': 'application/json', Authorization: 'Bearer valid-secret-key' };
  try {
    const h = await fetch(`${baseUrl}/health`, { headers });
    assert.equal(h.status, 503);
    const bad = await fetch(`${baseUrl}/v1/sync/push/vouchers`, { method: 'POST', headers, body: JSON.stringify({}) });
    assert.equal(bad.status, 400);
  } finally {
    server.close();
  }
});

test('CustomerDataAPI: enforces company isolation and duplicate voucher idempotency', async () => {
  const { pool, queries } = createMockPool();
  const app = createCustomerDataApp({ pool, apiKey: 'valid-secret-key', allowedTenantId: 'tenant-1', allowedCompanyId: 'comp-1' });
  const { server, baseUrl } = await startServer(app);
  try {
    const forbiddenComp = await fetch(`${baseUrl}/v1/sync/status`, {
      headers: { 'X-API-Key': 'valid-secret-key', 'X-Tenant-Id': 'tenant-1', 'X-Company-Id': 'comp-other' }
    });
    assert.equal(forbiddenComp.status, 403);

    const headers = { 'Content-Type': 'application/json', 'X-API-Key': 'valid-secret-key', 'X-Tenant-Id': 'tenant-1', 'X-Company-Id': 'comp-1' };
    const r1 = await fetch(`${baseUrl}/v1/sync/push/vouchers`, {
      method: 'POST', headers, body: JSON.stringify({ companyName: 'TestCo', vouchers: [{ voucherNumber: 'V-1', date: '2026-12-01', amount: 100 }] })
    });
    const r2 = await fetch(`${baseUrl}/v1/sync/push/vouchers`, {
      method: 'POST', headers, body: JSON.stringify({ companyName: 'TestCo', vouchers: [{ voucherNumber: 'V-1', date: '2026-12-01', amount: 100 }] })
    });
    assert.equal(r1.status, 200);
    assert.equal(r2.status, 200);
    assert.ok(queries.some((q) => q.sql.includes('ON DUPLICATE KEY UPDATE')));
  } finally {
    server.close();
  }
});

function signTestAdminJwt(payload, secret) {
  const h = Buffer.from(JSON.stringify({ alg: 'HS256', typ: 'JWT' })).toString('base64url');
  const p = Buffer.from(JSON.stringify(payload)).toString('base64url');
  const sig = crypto.createHmac('sha256', secret).update(`${h}.${p}`).digest('base64url');
  return `${h}.${p}.${sig}`;
}

test('Phase 10: verifyAdminJwt rejects forged, expired, invalid-sig, and non-admin tokens', () => {
  const secret = 'test-admin-secret-123';
  const now = Math.floor(Date.now() / 1000);
  assert.equal(verifyAdminJwt('', secret).status, 401);
  assert.equal(verifyAdminJwt(signTestAdminJwt({ sub: 'a1', role: 'ADMIN', iss: 'fss-customer-admin', aud: 'fss-customer-data-api', exp: now - 10 }, secret), secret).error, 'ADMIN_TOKEN_EXPIRED');
  assert.equal(verifyAdminJwt(signTestAdminJwt({ sub: 'a1', role: 'ADMIN', iss: 'fss-customer-admin', aud: 'fss-customer-data-api', exp: now + 60 }, 'wrong-secret'), secret).error, 'INVALID_ADMIN_SIGNATURE');
  assert.equal(verifyAdminJwt(signTestAdminJwt({ sub: 'a1', role: 'USER', iss: 'fss-customer-admin', aud: 'fss-customer-data-api', exp: now + 60 }, secret), secret).status, 403);
  const ok = verifyAdminJwt(signTestAdminJwt({ sub: 'admin-1', role: 'ADMIN', iss: 'fss-customer-admin', aud: 'fss-customer-data-api', exp: now + 60 }, secret), secret);
  assert.equal(ok.ok, true);
  assert.equal(ok.payload.sub, 'admin-1');
});

test('Phase 10: conflict endpoints reject forged X-Admin-Role/X-Admin-Id and enforce signed admin token + audit log', async () => {
  const queries = [];
  const mockConn = {
    beginTransaction: async () => {},
    commit: async () => {},
    rollback: async () => {},
    release: () => {},
    query: async (sql, params) => {
      queries.push({ sql, params });
      if (sql.includes('FOR UPDATE')) {
        return [[{ id: 7, company_id: 1, record_type: 'LEDGER', source_record_id: 'g1', tally_payload_json: { name: 'L1', openingBalance: 100 }, cloud_payload_json: { name: 'L1', opening_balance: 50 }, resolution_status: 'OPEN' }]];
      }
      return [[]];
    }
  };
  const mockPool = { query: async () => [[]], getConnection: async () => mockConn };
  const secret = 'test-admin-secret-123';
  const app = createCustomerDataApp({ pool: mockPool, apiKey: 'cust-key', allowedTenantId: 't1', allowedCompanyId: '1', adminJwtSecret: secret });
  const server = app.listen(0);
  const port = server.address().port;
  const base = `http://127.0.0.1:${port}`;
  try {
    const forged = await fetch(`${base}/v1/sync/conflicts`, { headers: { 'X-API-Key': 'cust-key', 'X-Tenant-Id': 't1', 'X-Company-Id': '1', 'X-Admin-Role': 'ADMIN', 'X-Admin-Id': 'forged-admin' } });
    assert.equal(forged.status, 401);

    const now = Math.floor(Date.now() / 1000);
    const token = signTestAdminJwt({ sub: 'real-admin', role: 'ADMIN', tenantId: 't1', companyId: '1', iss: 'fss-customer-admin', aud: 'fss-customer-data-api', exp: now + 60 }, secret);
    const ok = await fetch(`${base}/v1/sync/conflicts/7/resolve`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'X-API-Key': 'cust-key', 'X-Tenant-Id': 't1', 'X-Company-Id': '1', 'X-Admin-Token': token },
      body: JSON.stringify({ decision: 'RESOLVED_TALLY', reason: 'Verified' })
    });
    assert.equal(ok.status, 200);
    const body = await ok.json();
    assert.equal(body.resolvedBy, 'real-admin');
    assert.ok(queries.some(q => q.sql.includes('INSERT INTO sync_conflict_audit_logs')));
  } finally {
    server.close();
  }
});
