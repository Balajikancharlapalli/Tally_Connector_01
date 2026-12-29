import test from 'node:test';
import assert from 'node:assert/strict';
import http from 'node:http';
import { createApp } from '../src/app.js';

function request(server, method, path, body = null, token = null) {
  return new Promise((resolve, reject) => {
    const addr = server.address();
    const headers = { 'Content-Type': 'application/json' };
    if (token) headers.Authorization = `Bearer ${token}`;

    const req = http.request({ hostname: '127.0.0.1', port: addr.port, path, method, headers }, (res) => {
      let data = '';
      res.on('data', (chunk) => (data += chunk));
      res.on('end', () => resolve({ status: res.statusCode, body: data ? JSON.parse(data) : null }));
    });
    req.on('error', reject);
    if (body) req.write(JSON.stringify(body));
    req.end();
  });
}

test('Cloud API health, auth, companies, and sync endpoints', async () => {
  const healthyPool = { query: async () => [[{ 1: 1 }]] };
  const mockSyncRepo = { pushVouchers: async () => ({ persisted: 0 }) };
  const app = createApp({ dbPool: healthyPool, customerSyncRepo: mockSyncRepo });
  const server = app.listen(0);
  try {
    const health = await request(server, 'GET', '/health');
    assert.equal(health.status, 200);
    assert.equal(health.body.status, 'healthy');
    assert.equal(health.body.database, 'connected');
    assert.ok(health.body.timestamp);

    const unauth = await request(server, 'GET', '/v1/companies');
    assert.equal(unauth.status, 401);

    const login = await request(server, 'POST', '/v1/auth/login', {
      email: 'admin@customer.com',
      password: 'Password123!',
      deviceId: 'WIN-DEV-01'
    });
    assert.equal(login.status, 200);
    assert.ok(login.body.accessToken);

    const token = login.body.accessToken;
    const comp = await request(server, 'POST', '/v1/companies/register', {
      companyGuid: 'guid-123',
      companyName: 'Acme Pvt Ltd'
    }, token);
    assert.equal(comp.status, 201);
    assert.equal(comp.body.customerId, 1001);

    const push = await request(server, 'POST', '/v1/sync/push/vouchers', {
      companyGuid: 'guid-123',
      companyName: 'Acme Pvt Ltd',
      vouchers: []
    }, token);
    assert.equal(push.status, 200);
    assert.equal(push.body.accepted, true);
  } finally {
    server.close();
  }
});

test('Cloud API /health returns 503 when central database is unavailable', async () => {
  const failingPool = { query: async () => { throw new Error('ECONNREFUSED'); } };
  const app = createApp({ dbPool: failingPool });
  const server = app.listen(0);
  try {
    const health = await request(server, 'GET', '/health');
    assert.equal(health.status, 503);
    assert.equal(health.body.status, 'unhealthy');
    assert.equal(health.body.database, 'disconnected');
  } finally {
    server.close();
  }
});
