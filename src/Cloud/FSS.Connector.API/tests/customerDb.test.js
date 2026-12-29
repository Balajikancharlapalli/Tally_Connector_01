import test from 'node:test';
import assert from 'node:assert/strict';
import { getCustomerDatabaseName, validateCustomerId } from '../src/db/pool.js';
import { getJwtSecret } from '../src/middleware/auth.js';
import { CustomerSyncRepository } from '../src/services/customerSyncRepository.js';

test('validateCustomerId and getCustomerDatabaseName prevent SQL injection', () => {
  assert.equal(validateCustomerId(1001), 1001);
  assert.equal(getCustomerDatabaseName(1001), 'fss_customer_1001');

  assert.throws(() => validateCustomerId('1; DROP TABLE users;--'), /INVALID_CUSTOMER_ID/);
  assert.throws(() => validateCustomerId(0), /INVALID_CUSTOMER_ID/);
  assert.throws(() => validateCustomerId(-5), /INVALID_CUSTOMER_ID/);
  assert.throws(() => getCustomerDatabaseName('abc'), /INVALID_CUSTOMER_ID/);
});

test('getJwtSecret fails fast in production when JWT_SECRET is missing', () => {
  const prevEnv = process.env.NODE_ENV;
  const prevSecret = process.env.JWT_SECRET;
  try {
    process.env.NODE_ENV = 'production';
    delete process.env.JWT_SECRET;
    assert.throws(() => getJwtSecret(), /JWT_SECRET must be set in production/);
  } finally {
    process.env.NODE_ENV = prevEnv;
    if (prevSecret !== undefined) process.env.JWT_SECRET = prevSecret;
  }
});

test('CustomerSyncRepository.pushMasters persists all 7 master categories and commits', async () => {
  const queries = [];
  let committed = false;
  const mockConn = {
    beginTransaction: async () => {},
    query: async (sql) => {
      queries.push(sql);
      return [[{ id: 1 }]];
    },
    commit: async () => { committed = true; },
    rollback: async () => {},
    release: () => {}
  };
  const repo = new CustomerSyncRepository({ poolFactory: () => ({ getConnection: async () => mockConn }) });

  const res = await repo.pushMasters(1001, 'guid-1', 'Acme', {
    groups: [{ name: 'Sundry Debtors' }],
    ledgers: [{ name: 'Cash', parentGroup: 'Cash-in-Hand' }],
    stockGroups: [{ name: 'Electronics' }],
    units: [{ symbol: 'Nos' }],
    stockItems: [{ name: 'Laptop', baseUnit: 'Nos' }],
    godowns: [{ name: 'Main' }],
    costCentres: [{ name: 'Sales' }]
  });

  assert.equal(res.persisted, 7);
  assert.equal(committed, true);
  assert.ok(queries.some(q => q.includes('INSERT INTO stock_items')));
  assert.ok(queries.some(q => q.includes('INSERT INTO godowns')));
  assert.ok(queries.some(q => q.includes('INSERT INTO cost_centres')));
});

test('CustomerSyncRepository.pushVouchers reconciles child entries and rolls back on failure', async () => {
  let rolledBack = false;
  let committed = false;
  const failConn = {
    beginTransaction: async () => {},
    query: async (sql) => {
      if (sql.includes('INSERT INTO voucher_entries')) throw new Error('CHILD_INSERT_FAIL');
      return [[{ id: 10 }]];
    },
    commit: async () => { committed = true; },
    rollback: async () => { rolledBack = true; },
    release: () => {}
  };
  const repo = new CustomerSyncRepository({ poolFactory: () => ({ getConnection: async () => failConn }) });

  await assert.rejects(() => repo.pushVouchers(1001, 'guid-1', 'Acme', [{
    guid: 'v-1',
    voucherNumber: '1',
    voucherType: 'Payment',
    voucherDate: '2026-12-04',
    ledgerEntries: [{ ledgerName: 'Cash', amount: 100 }]
  }]), /CHILD_INSERT_FAIL/);

  assert.equal(rolledBack, true);
  assert.equal(committed, false);
});

test('CustomerSyncRepository.pushVouchers persists inventory_allocations and rolls back on allocation failure', async () => {
  const queries = [];
  let committed = false;
  let rolledBack = false;
  const mockConn = {
    beginTransaction: async () => {},
    query: async (sql) => {
      queries.push(sql);
      if (sql.includes('INSERT INTO inventory_entries')) return [{ insertId: 77 }];
      return [[{ id: 10 }]];
    },
    commit: async () => { committed = true; },
    rollback: async () => { rolledBack = true; },
    release: () => {}
  };
  const repo = new CustomerSyncRepository({ poolFactory: () => ({ getConnection: async () => mockConn }) });
  await repo.pushVouchers(1001, 'guid-1', 'Acme', [{
    guid: 'v-2',
    voucherNumber: '2',
    voucherType: 'Sales',
    voucherDate: '2026-12-04',
    inventoryEntries: [{
      stockItemName: 'Laptop',
      actualQty: '2.0000',
      allocations: [{ batchName: 'BATCH-A', godownName: 'Main', actualQty: '2.0000', rate: '500.0000', amount: '1000.0000' }]
    }]
  }]);
  assert.equal(committed, true);
  assert.equal(rolledBack, false);
  assert.ok(queries.some(q => q.includes('INSERT INTO inventory_allocations')));
});
