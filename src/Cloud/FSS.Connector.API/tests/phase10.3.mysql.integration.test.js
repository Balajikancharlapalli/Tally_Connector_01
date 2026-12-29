import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import mysql from 'mysql2/promise';
import crypto from 'node:crypto';
import { MySqlActivationRepository } from '../src/services/mysqlActivationRepository.js';

const runLive = process.env.FSS_LIVE_MYSQL_TEST === 'true';

function getIsolatedTestDbConfig() {
  const host = process.env.FSS_TEST_DB_HOST;
  const port = Number(process.env.FSS_TEST_DB_PORT);
  const user = process.env.FSS_TEST_DB_USER;
  const password = process.env.FSS_TEST_DB_PASSWORD;
  const database = process.env.FSS_TEST_DB_NAME;

  if (!host || !port || !user || !password || !database) {
    throw new Error('FSS_TEST_DB_HOST, FSS_TEST_DB_PORT, FSS_TEST_DB_USER, FSS_TEST_DB_PASSWORD, and FSS_TEST_DB_NAME must all be explicitly set.');
  }
  if (database === 'fss_connector_platform' || database === 'fss_connector_platform_staging') {
    throw new Error(`Refusing to run integration tests against protected database: ${database}`);
  }
  if (!/test|disposable/i.test(database)) {
    throw new Error(`Refusing to run integration tests: database "${database}" must contain "test" or "disposable".`);
  }
  return { host, port, user, password, database };
}

test('Phase 10.3 Live MySQL 8.4 Activation Repository & Concurrency Integration', { skip: !runLive }, async (t) => {
  const cfg = getIsolatedTestDbConfig();
  const setupConn = await mysql.createConnection({
    host: cfg.host,
    port: cfg.port,
    user: cfg.user,
    password: cfg.password,
    database: cfg.database,
    multipleStatements: true
  });
  try {
    for (const file of ['001_central_schema.sql', '002_phase10_licensing_sessions.sql', '003_phase10_3_activations.sql']) {
      const sql = fs.readFileSync(path.resolve('../../../database/central', file), 'utf8');
      await setupConn.query(sql);
    }
  } finally {
    await setupConn.end();
  }

  const pool = mysql.createPool({
    host: cfg.host,
    port: cfg.port,
    user: cfg.user,
    password: cfg.password,
    database: cfg.database,
    waitForConnections: true,
    connectionLimit: 10
  });

  const repo = new MySqlActivationRepository(pool);
  const testId = crypto.randomUUID().slice(0, 8);
  const customerCode = `CUST-${testId}`;
  const email = `phase10_3_${testId}@example.com`;
  let customerId = null;

  try {
    // Seed an approved customer using the actual 001_central_schema.sql columns
    const [custRes] = await pool.query(
      `INSERT INTO customers (customer_code, company_name, contact_email, status)
       VALUES (?, ?, ?, 'APPROVED')`,
      [customerCode, 'Phase 10.3 Test Co', email]
    );
    customerId = custRes.insertId;
    assert.ok(customerId > 0, 'Expected valid customer insertId');

    let serialNumber;
    let activationKey;
    let unlockKey;
    let connectorId;

    await t.test('1. requestActivation persists activation record in MySQL', async () => {
      const res = await repo.requestActivation(email);
      assert.equal(res.ok, true, `Expected requestActivation ok, got ${JSON.stringify(res)}`);
      assert.equal(res.status, 201);
      assert.ok(res.serialNumber, 'Expected serialNumber');
      assert.ok(res.activationKey, 'Expected activationKey');
      serialNumber = res.serialNumber;
      activationKey = res.activationKey;
    });

    await t.test('2. verifyActivationKey enforces atomic single-use under concurrent Promise.all', async () => {
      const attempts = Array.from({ length: 5 }, () =>
        repo.verifyActivationKey(serialNumber, activationKey)
      );

      const results = await Promise.all(attempts);
      const successes = results.filter((r) => r.ok === true);
      const failures = results.filter((r) => r.ok === false);

      assert.equal(successes.length, 1, `Expected exactly 1 success, got ${successes.length}`);
      assert.equal(failures.length, 4, `Expected 4 rejections, got ${failures.length}`);
      assert.ok(successes[0].unlockKey, 'Expected unlockKey from single success');
      assert.equal(successes[0].connectorId, email);
      unlockKey = successes[0].unlockKey;
      connectorId = successes[0].connectorId;
    });

    await t.test('3. completeUnlock enforces atomic single-use, rejects replay, and creates 1 active session', async () => {
      const attempts = Array.from({ length: 5 }, () =>
        repo.completeUnlock(connectorId, unlockKey, `WIN-CONN-${testId}`)
      );

      const results = await Promise.all(attempts);
      const successes = results.filter((r) => r.ok === true);
      const failures = results.filter((r) => r.ok === false);

      assert.equal(successes.length, 1, `Expected exactly 1 unlock success, got ${successes.length}`);
      assert.equal(failures.length, 4, `Expected 4 unlock rejections, got ${failures.length}`);

      // Replay after completion must also fail
      const replay = await repo.completeUnlock(connectorId, unlockKey, `WIN-CONN-${testId}`);
      assert.equal(replay.ok, false, 'Expected replay completeUnlock to fail');

      // Verify exactly 1 active session exists for this test customer
      const [sessions] = await pool.query(
        `SELECT id, product_type, status FROM active_sessions WHERE customer_id = ?`,
        [customerId]
      );
      assert.equal(sessions.length, 1, `Expected 1 active_session, got ${sessions.length}`);
      assert.equal(sessions[0].product_type, 'DESKTOP');
      assert.equal(sessions[0].status, 'ACTIVE');
    });
  } finally {
    if (customerId) {
      await pool.query('DELETE FROM active_sessions WHERE customer_id = ?', [customerId]).catch(() => {});
      await pool.query('DELETE FROM customer_activations WHERE customer_id = ?', [customerId]).catch(() => {});
      await pool.query('DELETE FROM customers WHERE id = ?', [customerId]).catch(() => {});
    }
    await pool.end();
  }
});
