import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'fs';
import path from 'path';
import mysql from 'mysql2/promise';
import { CustomerSyncRepository } from '../src/services/customerSyncRepository.js';
import { MySqlLicensingRepository } from '../src/services/mysqlLicensingRepository.js';
import { closeCentralPool, getCustomerPool } from '../src/db/pool.js';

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

test('MySQL 8.4 Integration: Central licensing, customer provisioning, masters, vouchers, rollback, and tenant isolation', { skip: !runLive }, async () => {
  const cfg = getIsolatedTestDbConfig();
  process.env.DB_HOST = cfg.host;
  process.env.DB_PORT = String(cfg.port);
  process.env.DB_USER = cfg.user;
  process.env.DB_PASSWORD = cfg.password;
  process.env.DB_NAME = cfg.database;
  process.env.FSS_ENABLE_LEGACY_CUSTOMER_DB = 'true';

  const conn = await mysql.createConnection({
    host: cfg.host,
    port: cfg.port,
    user: cfg.user,
    password: cfg.password,
    database: cfg.database,
    multipleStatements: true
  });

  try {
    const sql001 = fs.readFileSync(path.resolve('../../../database/central/001_central_schema.sql'), 'utf8');
    const sql002 = fs.readFileSync(path.resolve('../../../database/central/002_phase10_licensing_sessions.sql'), 'utf8');
    await conn.query(sql001);
    await conn.query(sql002);

    await conn.query('INSERT IGNORE INTO customers (id, customer_code, company_name, contact_email) VALUES (1001, "C1001", "Tenant A", "a@test.local"), (1002, "C1002", "Tenant B", "b@test.local")');

    const licensingRepo = new MySqlLicensingRepository();
    await licensingRepo.approveCustomer(1001, 1);
    const issued = await licensingRepo.issueLicence(1001, 1);
    assert.equal(issued.ok, true);

    const syncRepo = new CustomerSyncRepository();
    await syncRepo.provisionCustomerDatabase(1001);
    await syncRepo.provisionCustomerDatabase(1002);

    // A. Insert pre-migration voucher & inventory entry before applying 002_proposed_inventory_allocations.sql
    const poolA = getCustomerPool(1001);
    await poolA.query("INSERT INTO tally_companies (company_guid, company_name, tally_version) VALUES ('guid-a', 'Tenant A', 'TallyPrime')");
    const [preComp] = await poolA.query("SELECT id FROM tally_companies WHERE company_guid = 'guid-a'");
    const [preVch] = await poolA.query("INSERT INTO vouchers (company_id, tally_guid, voucher_number, voucher_type, voucher_date, total_amount) VALUES (?, 'v-pre', 'PRE-1', 'Sales', '2026-12-01', 100.0000)", [preComp[0].id]);
    const [preIe] = await poolA.query("INSERT INTO inventory_entries (voucher_id, stock_item_name, actual_qty) VALUES (?, 'PreMigrationItem', 4.1234)", [preVch.insertId]);

    const allocSql = fs.readFileSync(path.resolve('../../../database/customer/002_proposed_inventory_allocations.sql'), 'utf8');
    await poolA.query(allocSql);
    await getCustomerPool(1002).query(allocSql);

    const [postIe] = await poolA.query("SELECT id, voucher_id, actual_qty FROM inventory_entries WHERE id = ?", [preIe.insertId]);
    assert.equal(postIe.length, 1);
    assert.equal(postIe[0].voucher_id, preVch.insertId);
    assert.equal(String(postIe[0].actual_qty), '4.1234');

    const mRes = await syncRepo.pushMasters(1001, 'guid-a', 'Tenant A', {
      groups: [{ name: 'Sundry Debtors' }],
      ledgers: [{ name: 'Cash', parentGroup: 'Cash-in-Hand', openingBalance: '1234.5678' }],
      stockGroups: [{ name: 'Electronics' }],
      units: [{ symbol: 'Nos' }],
      stockItems: [{ name: 'Laptop', baseUnit: 'Nos' }],
      godowns: [{ name: 'Main' }],
      costCentres: [{ name: 'Sales' }]
    });
    assert.equal(mRes.persisted, 7);

    const vRes = await syncRepo.pushVouchers(1001, 'guid-a', 'Tenant A', [{
      guid: 'v-1001',
      voucherNumber: '1',
      voucherType: 'Payment',
      voucherDate: '2026-12-04',
      totalAmount: '500.2500',
      ledgerEntries: [
        { ledgerName: 'Cash', isDeemedPositive: false, amount: '500.2500' },
        { ledgerName: 'Expense', isDeemedPositive: true, amount: '-500.2500' }
      ],
      inventoryEntries: [
        {
          stockItemName: 'Laptop',
          godownName: 'Main',
          actualQty: '3.5000',
          billedQty: '3.5000',
          rate: '500.2500',
          amount: '1750.8750',
          allocations: [
            { guid: 'alloc-1', batchName: 'BATCH-A', godownName: 'Main', trackingNumber: 'TRK-101', actualQty: '2.0000', billedQty: '2.0000', rate: '500.2500', amount: '1000.5000' },
            { guid: 'alloc-2', batchName: 'BATCH-B', godownName: 'Branch', trackingNumber: 'TRK-102', actualQty: '1.5000', billedQty: '1.5000', rate: '500.2500', amount: '750.3750' }
          ]
        }
      ]
    }]);
    assert.equal(vRes.persisted, 1);

    const [allocRows] = await getCustomerPool(1001).query('SELECT batch_name, godown_name, tracking_number, actual_qty, amount FROM inventory_allocations ORDER BY id');
    assert.equal(allocRows.length, 2);
    assert.equal(allocRows[0].batch_name, 'BATCH-A');
    assert.equal(String(allocRows[0].actual_qty), '2.0000');
    assert.equal(allocRows[1].tracking_number, 'TRK-102');
    assert.equal(String(allocRows[1].actual_qty), '1.5000');
    assert.equal(String(allocRows[1].amount), '750.3750');

    // Reconcile to 1 allocation on update
    await syncRepo.pushVouchers(1001, 'guid-a', 'Tenant A', [{
      guid: 'v-1001',
      voucherNumber: '1',
      voucherType: 'Payment',
      voucherDate: '2026-12-04',
      totalAmount: '500.2500',
      ledgerEntries: [
        { ledgerName: 'Cash', isDeemedPositive: false, amount: '500.2500' },
        { ledgerName: 'Expense', isDeemedPositive: true, amount: '-500.2500' }
      ],
      inventoryEntries: [
        {
          stockItemName: 'Laptop',
          actualQty: '1.0000',
          allocations: [{ guid: 'alloc-3', batchName: 'BATCH-C', godownName: 'Main', trackingNumber: 'TRK-103', actualQty: '1.0000', billedQty: '1.0000', rate: '500.2500', amount: '500.2500' }]
        }
      ]
    }]);
    const [reconciledRows] = await getCustomerPool(1001).query('SELECT batch_name FROM inventory_allocations');
    assert.equal(reconciledRows.length, 1);
    assert.equal(reconciledRows[0].batch_name, 'BATCH-C');

    // C. Real MySQL Transaction Rollback on allocation failure
    await assert.rejects(() => syncRepo.pushVouchers(1001, 'guid-a', 'Tenant A', [{
      guid: 'v-rollback',
      voucherNumber: 'RB-1',
      voucherType: 'Sales',
      voucherDate: '2026-12-04',
      inventoryEntries: [{
        stockItemName: 'Laptop',
        allocations: [{ batchName: 'BAD', actualQty: 'NOT_A_DECIMAL' }]
      }]
    }]));
    const [rbRows] = await getCustomerPool(1001).query("SELECT COUNT(*) AS cnt FROM vouchers WHERE tally_guid = 'v-rollback'");
    assert.equal(rbRows[0].cnt, 0);

    // Tenant B remains isolated (0 vouchers)
    const [bRows] = await getCustomerPool(1002).query('SELECT COUNT(*) AS cnt FROM vouchers');
    assert.equal(bRows[0].cnt, 0);
  } finally {
    await closeCentralPool();
    await conn.end();
  }
});
