import fs from 'fs';
import path from 'path';
import mysql from 'mysql2/promise';
import { getCentralPool, getCustomerDatabaseName, getCustomerPool, validateCustomerId } from '../db/pool.js';

export class CustomerSyncRepository {
  constructor(options = {}) {
    this.poolFactory = options.poolFactory || getCustomerPool;
    this.centralPoolFactory = options.centralPoolFactory || getCentralPool;
  }

  async provisionCustomerDatabase(customerId) {
    if (process.env.FSS_ENABLE_LEGACY_CUSTOMER_DB !== 'true') {
      return {
        customerId: validateCustomerId(customerId),
        provisioned: false,
        mode: 'CUSTOMER_OWNED_API',
        message: 'FSS-hosted customer accounting database provisioning is disabled; customers host their own accounting database and API.'
      };
    }
    const id = validateCustomerId(customerId);
    const dbName = getCustomerDatabaseName(id);
    const schemaPath = path.resolve('../../../database/customer/001_customer_schema.sql');
    const schemaSql = fs.readFileSync(schemaPath, 'utf8');

    const rootConn = await mysql.createConnection({
      host: process.env.DB_HOST || 'localhost',
      port: Number(process.env.DB_PORT || 3306),
      user: process.env.DB_PROVISION_USER || process.env.DB_USER || 'root',
      password: process.env.DB_PROVISION_PASSWORD || process.env.DB_PASSWORD || '',
      multipleStatements: true
    });

    try {
      await rootConn.query(`CREATE DATABASE IF NOT EXISTS \`${dbName}\` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci`);
      await rootConn.query(`USE \`${dbName}\``);
      await rootConn.query(schemaSql);
    } finally {
      await rootConn.end();
    }

    const central = this.centralPoolFactory();
    await central.query(
      'INSERT INTO customer_databases (customer_id, db_host, db_port, db_name, db_user, db_password_encrypted, is_provisioned) VALUES (?, ?, ?, ?, ?, ?, 1) ON DUPLICATE KEY UPDATE is_provisioned = 1',
      [id, process.env.DB_HOST || 'localhost', Number(process.env.DB_PORT || 3306), dbName, process.env.DB_USER || 'root', 'MANAGED_BY_ENV']
    );
    return { customerId: id, dbName, provisioned: true };
  }

  async pushMasters(customerId, companyGuid, companyName, bundle = {}) {
    const pool = this.poolFactory(customerId);
    const conn = await pool.getConnection();
    try {
      await conn.beginTransaction();
      await conn.query(
        'INSERT INTO tally_companies (company_guid, company_name, tally_version) VALUES (?, ?, ?) ON DUPLICATE KEY UPDATE company_name = VALUES(company_name)',
        [companyGuid || companyName, companyName, 'TallyPrime']
      );
      const [compRows] = await conn.query('SELECT id FROM tally_companies WHERE company_guid = ?', [companyGuid || companyName]);
      const companyId = compRows[0].id;

      let persisted = 0;
      for (const g of bundle.groups || bundle.Groups || []) {
        await conn.query(
          'INSERT INTO `groups` (company_id, tally_guid, name, parent_name, is_revenue, is_deemed_positive, alter_id) VALUES (?, ?, ?, ?, ?, ?, ?) ON DUPLICATE KEY UPDATE parent_name = VALUES(parent_name), alter_id = VALUES(alter_id)',
          [companyId, g.guid || g.Guid || g.name || g.Name, g.name || g.Name, g.parentName || g.ParentName || null, g.isRevenue ? 1 : 0, g.isDeemedPositive ? 1 : 0, Number(g.alterId || g.AlterId || 0)]
        );
        persisted++;
      }
      for (const l of bundle.ledgers || bundle.Ledgers || []) {
        await conn.query(
          'INSERT INTO ledgers (company_id, tally_guid, name, alias, parent_group, opening_balance, closing_balance, gstin, state_name, alter_id) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?) ON DUPLICATE KEY UPDATE parent_group = VALUES(parent_group), opening_balance = VALUES(opening_balance), closing_balance = VALUES(closing_balance), alter_id = VALUES(alter_id)',
          [companyId, l.guid || l.Guid || l.name || l.Name, l.name || l.Name, l.alias || l.Alias || null, l.parentGroup || l.ParentGroup || 'Primary', String(l.openingBalance ?? l.OpeningBalance ?? '0'), String(l.closingBalance ?? l.ClosingBalance ?? '0'), l.gstin || l.Gstin || null, l.stateName || l.StateName || null, Number(l.alterId || l.AlterId || 0)]
        );
        persisted++;
      }
      for (const sg of bundle.stockGroups || bundle.StockGroups || []) {
        await conn.query(
          'INSERT INTO stock_groups (company_id, tally_guid, name, parent_name, alter_id) VALUES (?, ?, ?, ?, ?) ON DUPLICATE KEY UPDATE parent_name = VALUES(parent_name), alter_id = VALUES(alter_id)',
          [companyId, sg.guid || sg.Guid || sg.name || sg.Name, sg.name || sg.Name, sg.parentName || sg.ParentName || null, Number(sg.alterId || sg.AlterId || 0)]
        );
        persisted++;
      }
      for (const u of bundle.units || bundle.Units || []) {
        const sym = u.symbol || u.Symbol || u.name || u.Name;
        await conn.query(
          'INSERT INTO units (company_id, tally_guid, symbol, formal_name, uqc, decimal_places, alter_id) VALUES (?, ?, ?, ?, ?, ?, ?) ON DUPLICATE KEY UPDATE formal_name = VALUES(formal_name), decimal_places = VALUES(decimal_places), alter_id = VALUES(alter_id)',
          [companyId, u.guid || u.Guid || sym, sym, u.formalName || u.FormalName || null, u.uqc || u.Uqc || null, Number(u.decimalPlaces ?? u.DecimalPlaces ?? 2), Number(u.alterId || u.AlterId || 0)]
        );
        persisted++;
      }
      for (const si of bundle.stockItems || bundle.StockItems || []) {
        await conn.query(
          'INSERT INTO stock_items (company_id, tally_guid, name, alias, parent_group, category, base_unit, hsn_code, opening_balance, opening_rate, opening_value, alter_id) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?) ON DUPLICATE KEY UPDATE base_unit = VALUES(base_unit), hsn_code = VALUES(hsn_code), alter_id = VALUES(alter_id)',
          [companyId, si.guid || si.Guid || si.name || si.Name, si.name || si.Name, si.alias || si.Alias || null, si.parentGroup || si.ParentGroup || null, si.category || si.Category || null, si.baseUnit || si.BaseUnit || null, si.hsnCode || si.HsnCode || null, String(si.openingBalance ?? si.OpeningBalance ?? '0'), String(si.openingRate ?? si.OpeningRate ?? '0'), String(si.openingValue ?? si.OpeningValue ?? '0'), Number(si.alterId || si.AlterId || 0)]
        );
        persisted++;
      }
      for (const gd of bundle.godowns || bundle.Godowns || []) {
        await conn.query(
          'INSERT INTO godowns (company_id, tally_guid, name, parent_name, alter_id) VALUES (?, ?, ?, ?, ?) ON DUPLICATE KEY UPDATE parent_name = VALUES(parent_name), alter_id = VALUES(alter_id)',
          [companyId, gd.guid || gd.Guid || gd.name || gd.Name, gd.name || gd.Name, gd.parentName || gd.ParentName || null, Number(gd.alterId || gd.AlterId || 0)]
        );
        persisted++;
      }
      for (const cc of bundle.costCentres || bundle.CostCentres || []) {
        await conn.query(
          'INSERT INTO cost_centres (company_id, tally_guid, name, category, parent_name, alter_id) VALUES (?, ?, ?, ?, ?, ?) ON DUPLICATE KEY UPDATE category = VALUES(category), parent_name = VALUES(parent_name), alter_id = VALUES(alter_id)',
          [companyId, cc.guid || cc.Guid || cc.name || cc.Name, cc.name || cc.Name, cc.category || cc.Category || null, cc.parentName || cc.ParentName || null, Number(cc.alterId || cc.AlterId || 0)]
        );
        persisted++;
      }

      await conn.commit();
      return { persisted };
    } catch (err) {
      await conn.rollback();
      throw err;
    } finally {
      conn.release();
    }
  }

  async pushVouchers(customerId, companyGuid, companyName, vouchers = []) {
    const pool = this.poolFactory(customerId);
    const conn = await pool.getConnection();
    try {
      await conn.beginTransaction();
      await conn.query(
        'INSERT INTO tally_companies (company_guid, company_name, tally_version) VALUES (?, ?, ?) ON DUPLICATE KEY UPDATE company_name = VALUES(company_name)',
        [companyGuid || companyName, companyName, 'TallyPrime']
      );
      const [compRows] = await conn.query('SELECT id FROM tally_companies WHERE company_guid = ?', [companyGuid || companyName]);
      const companyId = compRows[0].id;

      let persisted = 0;
      for (const v of vouchers) {
        const guid = v.guid || v.Guid;
        if (!guid) throw new Error('VALIDATION_ERROR: Voucher GUID is required.');

        await conn.query(
          `INSERT INTO vouchers (company_id, tally_guid, master_id, alter_id, voucher_number, voucher_type, voucher_date, reference_number, party_ledger_name, narration, total_amount, is_cancelled, is_optional, source_system)
           VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, 'TALLY')
           ON DUPLICATE KEY UPDATE alter_id = VALUES(alter_id), voucher_number = VALUES(voucher_number), total_amount = VALUES(total_amount), narration = VALUES(narration), is_cancelled = VALUES(is_cancelled)`,
          [companyId, guid, v.masterId ?? v.MasterId ?? null, Number(v.alterId ?? v.AlterId ?? 0), v.voucherNumber || v.VoucherNumber, v.voucherType || v.VoucherType, (v.voucherDate || v.VoucherDate || '').slice(0, 10), v.referenceNumber || v.ReferenceNumber || null, v.partyLedgerName || v.PartyLedgerName || null, v.narration || v.Narration || null, String(v.totalAmount ?? v.TotalAmount ?? '0'), (v.isCancelled ?? v.IsCancelled) ? 1 : 0, (v.isOptional ?? v.IsOptional) ? 1 : 0]
        );

        const [vRows] = await conn.query('SELECT id FROM vouchers WHERE company_id = ? AND tally_guid = ?', [companyId, guid]);
        const voucherId = vRows[0].id;

        await conn.query('DELETE FROM voucher_entries WHERE voucher_id = ?', [voucherId]);
        for (const le of v.ledgerEntries || v.LedgerEntries || []) {
          await conn.query(
            'INSERT INTO voucher_entries (voucher_id, ledger_name, is_deemed_positive, amount, cost_centre_name, bill_allocations_json) VALUES (?, ?, ?, ?, ?, ?)',
            [voucherId, le.ledgerName || le.LedgerName, (le.isDeemedPositive ?? le.IsDeemedPositive) ? 1 : 0, String(le.amount ?? le.Amount ?? '0'), le.costCentreName || le.CostCentreName || null, le.billAllocations ? JSON.stringify(le.billAllocations) : null]
          );
        }

        await conn.query('DELETE FROM inventory_entries WHERE voucher_id = ?', [voucherId]);
        for (const ie of v.inventoryEntries || v.InventoryEntries || []) {
          const [ieRes] = await conn.query(
            'INSERT INTO inventory_entries (voucher_id, stock_item_name, godown_name, is_deemed_positive, actual_qty, billed_qty, rate, amount, unit_symbol) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)',
            [voucherId, ie.stockItemName || ie.StockItemName, ie.godownName || ie.GodownName || null, (ie.isDeemedPositive ?? ie.IsDeemedPositive) ? 1 : 0, String(ie.actualQty ?? ie.ActualQty ?? '0'), String(ie.billedQty ?? ie.BilledQty ?? '0'), String(ie.rate ?? ie.Rate ?? '0'), String(ie.amount ?? ie.Amount ?? '0'), ie.unitSymbol || ie.UnitSymbol || null]
          );
          const inventoryEntryId = ieRes?.insertId;
          for (const alloc of ie.allocations || ie.Allocations || ie.batchAllocations || ie.BatchAllocations || []) {
            await conn.query(
              'INSERT INTO inventory_allocations (inventory_entry_id, tally_allocation_guid, batch_name, godown_name, tracking_number, actual_qty, billed_qty, rate, amount) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)',
              [inventoryEntryId, alloc.guid || alloc.Guid || null, alloc.batchName || alloc.BatchName || null, alloc.godownName || alloc.GodownName || null, alloc.trackingNumber || alloc.TrackingNumber || null, String(alloc.actualQty ?? alloc.ActualQty ?? '0'), String(alloc.billedQty ?? alloc.BilledQty ?? '0'), String(alloc.rate ?? alloc.Rate ?? '0'), String(alloc.amount ?? alloc.Amount ?? '0')]
            );
          }
        }

        persisted++;
      }
      await conn.commit();
      return { persisted };
    } catch (err) {
      await conn.rollback();
      throw err;
    } finally {
      conn.release();
    }
  }

  async pushReport(customerId, companyGuid, companyName, report = {}) {
    const pool = this.poolFactory(customerId);
    const conn = await pool.getConnection();
    try {
      await conn.beginTransaction();
      await conn.query(
        'INSERT INTO tally_companies (company_guid, company_name, tally_version) VALUES (?, ?, ?) ON DUPLICATE KEY UPDATE company_name = VALUES(company_name)',
        [companyGuid || companyName, companyName, 'TallyPrime']
      );
      const [compRows] = await conn.query('SELECT id FROM tally_companies WHERE company_guid = ?', [companyGuid || companyName]);
      const companyId = compRows[0].id;
      await conn.query(
        'INSERT INTO sync_jobs (company_id, job_type, direction, status, total_records, processed_records) VALUES (?, ?, ?, ?, 1, 1)',
        [companyId, 'MANUAL', 'TALLY_TO_CLOUD', 'COMPLETED']
      );
      await conn.commit();
      return { persisted: 1, reportName: report.reportName || report.ReportName || 'Report' };
    } catch (err) {
      await conn.rollback();
      throw err;
    } finally {
      conn.release();
    }
  }

  async queueExportItem(customerId, { companyId = 1, integrationId, recordType, payload }) {
    const id = validateCustomerId(customerId);
    const pool = this.poolFactory(id);
    const [res] = await pool.query(
      `INSERT INTO export_queue (company_id, integration_id, record_type, payload_json, status)
       VALUES (?, ?, ?, ?, 'PENDING')
       ON DUPLICATE KEY UPDATE payload_json = VALUES(payload_json), status = 'PENDING', error_code = NULL, error_message = NULL`,
      [companyId, integrationId, recordType, JSON.stringify(payload || {})]
    );
    return { queued: true, id: res.insertId, integrationId, recordType };
  }

  async pullPendingExports(customerId, recordType, limit = 50) {
    const id = validateCustomerId(customerId);
    const pool = this.poolFactory(id);
    const conn = await pool.getConnection();
    try {
      await conn.beginTransaction();
      const [rows] = await conn.query(
        `SELECT id, company_id AS companyId, integration_id AS integrationId, record_type AS recordType, payload_json AS payload
         FROM export_queue
         WHERE record_type = ? AND status = 'PENDING'
         ORDER BY id ASC LIMIT ? FOR UPDATE`,
        [recordType, Number(limit)]
      );
      if (rows.length > 0) {
        const ids = rows.map((r) => r.id);
        await conn.query(
          `UPDATE export_queue SET status = 'PROCESSING' WHERE id IN (?)`,
          [ids]
        );
      }
      await conn.commit();
      return { customerId: id, items: rows };
    } catch (err) {
      await conn.rollback().catch(() => {});
      throw err;
    } finally {
      conn.release();
    }
  }

  async acknowledgeExports(customerId, { integrationIds = [], status = 'EXPORTED', errorCode = null, errorMessage = null }) {
    const id = validateCustomerId(customerId);
    if (!Array.isArray(integrationIds) || integrationIds.length === 0) {
      return { acknowledged: 0 };
    }
    const pool = this.poolFactory(id);
    const finalStatus = status === 'FAILED' ? 'FAILED' : 'EXPORTED';
    const [res] = await pool.query(
      `UPDATE export_queue
       SET status = ?, error_code = ?, error_message = ?,
           retry_count = IF(? = 'FAILED', retry_count + 1, retry_count)
       WHERE integration_id IN (?)`,
      [finalStatus, errorCode, errorMessage, finalStatus, integrationIds]
    );
    return { acknowledged: res.affectedRows, status: finalStatus };
  }
}
