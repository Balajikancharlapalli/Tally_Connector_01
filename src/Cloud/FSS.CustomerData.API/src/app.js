import crypto from 'crypto';
import express from 'express';
import helmet from 'helmet';

function timingSafeEquals(a, b) {
  const bufA = Buffer.from(String(a || ''), 'utf8');
  const bufB = Buffer.from(String(b || ''), 'utf8');
  if (bufA.length === 0 || bufA.length !== bufB.length) return false;
  return crypto.timingSafeEqual(bufA, bufB);
}

export function createCustomerAuthMiddleware({ apiKey, allowedTenantId = '', allowedCompanyId = '' }) {
  return (req, res, next) => {
    const authHeader = req.headers.authorization || '';
    const bearer = authHeader.startsWith('Bearer ') ? authHeader.slice(7).trim() : '';
    const headerKey = String(req.headers['x-api-key'] || '').trim();
    const provided = bearer || headerKey;

    if (!apiKey || !timingSafeEquals(provided, apiKey)) {
      return res.status(401).json({ error: 'UNAUTHORIZED', message: 'Invalid or missing Customer API key.' });
    }

    const tenantId = String(req.headers['x-tenant-id'] || '').trim();
    if (allowedTenantId && tenantId && tenantId !== allowedTenantId) {
      return res.status(403).json({ error: 'FORBIDDEN_TENANT', message: 'Tenant identifier is not authorized.' });
    }

    const companyId = String(req.headers['x-company-id'] || '').trim();
    if (allowedCompanyId && companyId && companyId !== allowedCompanyId) {
      return res.status(403).json({ error: 'FORBIDDEN_COMPANY', message: 'Company identifier is not authorized.' });
    }

    req.customerContext = {
      tenantId: tenantId || allowedTenantId || 'default',
      companyId: companyId || allowedCompanyId || null
    };
    return next();
  };
}

export function verifyAdminJwt(token, secret) {
  if (!token || !secret) return { ok: false, status: 401, error: 'ADMIN_AUTH_REQUIRED' };
  const parts = String(token).split('.');
  if (parts.length !== 3) return { ok: false, status: 401, error: 'INVALID_ADMIN_TOKEN' };
  const [hB64, pB64, sigB64] = parts;
  const expectedSig = crypto.createHmac('sha256', secret).update(`${hB64}.${pB64}`).digest('base64url');
  if (!timingSafeEquals(sigB64, expectedSig)) return { ok: false, status: 401, error: 'INVALID_ADMIN_SIGNATURE' };
  let payload;
  try {
    payload = JSON.parse(Buffer.from(pB64, 'base64url').toString('utf8'));
  } catch {
    return { ok: false, status: 401, error: 'INVALID_ADMIN_TOKEN' };
  }
  const now = Math.floor(Date.now() / 1000);
  if (!payload.exp || Number(payload.exp) <= now) return { ok: false, status: 401, error: 'ADMIN_TOKEN_EXPIRED' };
  if (payload.iss !== 'fss-customer-admin' || payload.aud !== 'fss-customer-data-api' || payload.role !== 'ADMIN' || !payload.sub) {
    return { ok: false, status: 403, error: 'FORBIDDEN_ADMIN' };
  }
  return { ok: true, payload };
}

export function createCustomerDataApp({ pool, apiKey, allowedTenantId = '', allowedCompanyId = '', adminJwtSecret = process.env.CUSTOMER_ADMIN_JWT_SECRET || '' }) {
  const app = express();
  app.use(helmet());
  app.use(express.json({ limit: '10mb' }));

  const requireCustomerAuth = createCustomerAuthMiddleware({ apiKey, allowedTenantId, allowedCompanyId });

  app.get('/health', requireCustomerAuth, async (_req, res) => {
    try {
      await pool.query('SELECT 1');
      return res.json({ status: 'healthy', database: 'connected', version: '1.0.0' });
    } catch {
      return res.status(503).json({ status: 'unhealthy', database: 'disconnected' });
    }
  });

  const v1 = express.Router();
  v1.use(requireCustomerAuth);

  v1.get('/sync/status', (_req, res) => {
    return res.json({ status: 'IDLE', version: '1.0.0' });
  });

  v1.post('/sync/push/masters', async (req, res) => {
    const { companyGuid, companyName, bundle } = req.body || {};
    if (!companyName || (!bundle && !req.body)) {
      return res.status(400).json({ error: 'VALIDATION_ERROR' });
    }
    const conn = await pool.getConnection();
    try {
      await conn.beginTransaction();
      await conn.query(
        'INSERT INTO tally_companies (company_guid, company_name, tally_version) VALUES (?, ?, ?) ON DUPLICATE KEY UPDATE company_name = VALUES(company_name)',
        [companyGuid || companyName, companyName, 'TallyPrime']
      );
      const [compRows] = await conn.query('SELECT id FROM tally_companies WHERE company_guid = ?', [companyGuid || companyName]);
      const companyId = compRows[0].id;
      const data = bundle || req.body;
      let count = 0;
      let staleSkipped = 0;
      let conflicts = 0;

      for (const l of (data.ledgers || [])) {
        const tallyGuid = l.guid || l.name;
        const incomingAlterId = Number(l.alterId || 0);
        const [existingRows] = await conn.query(
          'SELECT id, name, parent_group, opening_balance, alter_id, source_system FROM ledgers WHERE company_id = ? AND tally_guid = ?',
          [companyId, tallyGuid]
        );
        if (existingRows.length > 0) {
          const ex = existingRows[0];
          if (ex.source_system && ex.source_system !== 'TALLY') {
            await conn.query(
              'INSERT INTO sync_conflicts (company_id, record_type, source_record_id, tally_payload_json, cloud_payload_json, resolution_status) VALUES (?, ?, ?, ?, ?, ?)',
              [companyId, 'LEDGER', tallyGuid, JSON.stringify(l), JSON.stringify(ex), 'OPEN']
            );
            conflicts++;
            continue;
          }
          const existingAlterId = Number(ex.alter_id || 0);
          if (incomingAlterId > 0 && existingAlterId > 0 && incomingAlterId <= existingAlterId) {
            staleSkipped++;
            continue;
          }
        }
        await conn.query(
          `INSERT INTO ledgers (company_id, tally_guid, name, parent_group, opening_balance, alter_id, source_system)
           VALUES (?, ?, ?, ?, ?, ?, 'TALLY')
           ON DUPLICATE KEY UPDATE name = VALUES(name), parent_group = VALUES(parent_group), opening_balance = VALUES(opening_balance), alter_id = VALUES(alter_id)`,
          [companyId, tallyGuid, l.name, l.parentGroup || l.parent || 'Sundry Debtors', Number(l.openingBalance || 0), incomingAlterId]
        );
        count++;
      }

      await conn.query(
        'INSERT INTO sync_jobs (company_id, job_type, direction, status, total_records, processed_records) VALUES (?, ?, ?, ?, ?, ?)',
        [companyId, 'MANUAL', 'TALLY_TO_CLOUD', 'COMPLETED', count, count]
      );
      await conn.commit();
      return res.json({ status: 'OK', persisted: count, staleSkipped, conflicts });
    } catch {
      await conn.rollback().catch(() => {});
      return res.status(503).json({ error: 'CUSTOMER_DB_UNAVAILABLE', message: 'Failed to persist masters.' });
    } finally {
      conn.release();
    }
  });

  v1.post('/sync/push/vouchers', async (req, res) => {
    const { companyGuid, companyName, vouchers } = req.body || {};
    if (!companyName || !Array.isArray(vouchers)) {
      return res.status(400).json({ error: 'VALIDATION_ERROR' });
    }
    const conn = await pool.getConnection();
    try {
      await conn.beginTransaction();
      await conn.query(
        'INSERT INTO tally_companies (company_guid, company_name, tally_version) VALUES (?, ?, ?) ON DUPLICATE KEY UPDATE company_name = VALUES(company_name)',
        [companyGuid || companyName, companyName, 'TallyPrime']
      );
      const [compRows] = await conn.query('SELECT id FROM tally_companies WHERE company_guid = ?', [companyGuid || companyName]);
      const companyId = compRows[0].id;
      let count = 0;
      let staleSkipped = 0;
      let conflicts = 0;

      for (const v of vouchers) {
        const tallyGuid = v.guid || v.voucherNumber;
        const incomingAlterId = Number(v.alterId || 0);
        const entries = v.ledgerEntries || v.entries || [];
        if (entries.length > 0) {
          let dr = 0;
          let cr = 0;
          for (const e of entries) {
            const amt = Math.abs(Number(e.amount || 0));
            if (e.isDeemedPositive) dr += amt;
            else cr += amt;
          }
          if (Math.abs(dr - cr) > 0.01) {
            await conn.rollback().catch(() => {});
            return res.status(400).json({ error: 'UNBALANCED_VOUCHER', message: `Voucher ${v.voucherNumber} debit (${dr}) != credit (${cr}).` });
          }
        }

        const [existingRows] = await conn.query(
          'SELECT id, voucher_number, voucher_type, voucher_date, party_ledger_name, total_amount, narration, alter_id, source_system FROM vouchers WHERE company_id = ? AND tally_guid = ?',
          [companyId, tallyGuid]
        );
        if (existingRows.length > 0) {
          const ex = existingRows[0];
          if (ex.source_system && ex.source_system !== 'TALLY') {
            await conn.query(
              'INSERT INTO sync_conflicts (company_id, record_type, source_record_id, tally_payload_json, cloud_payload_json, resolution_status) VALUES (?, ?, ?, ?, ?, ?)',
              [companyId, 'VOUCHER', tallyGuid, JSON.stringify(v), JSON.stringify(ex), 'OPEN']
            );
            conflicts++;
            continue;
          }
          const existingAlterId = Number(ex.alter_id || 0);
          if (incomingAlterId > 0 && existingAlterId > 0 && incomingAlterId <= existingAlterId) {
            staleSkipped++;
            continue;
          }
        }

        const rawDate = (v.voucherDate || v.date || '').toString().slice(0, 10);
        const partyName = v.partyLedgerName || v.partyName || null;
        const totalAmount = Number(v.totalAmount ?? v.amount ?? 0);
        await conn.query(
          `INSERT INTO vouchers (company_id, tally_guid, master_id, alter_id, voucher_number, voucher_type, voucher_date, reference_number, party_ledger_name, narration, total_amount, source_system)
           VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, 'TALLY')
           ON DUPLICATE KEY UPDATE
             voucher_number = VALUES(voucher_number),
             voucher_type = VALUES(voucher_type),
             voucher_date = VALUES(voucher_date),
             reference_number = VALUES(reference_number),
             party_ledger_name = VALUES(party_ledger_name),
             narration = VALUES(narration),
             total_amount = VALUES(total_amount),
             alter_id = VALUES(alter_id)`,
          [companyId, tallyGuid, v.masterId ?? null, incomingAlterId, v.voucherNumber, v.voucherType || 'Sales', rawDate, v.referenceNumber || null, partyName, v.narration || null, totalAmount]
        );
        if (entries.length > 0) {
          const [vRows] = await conn.query('SELECT id FROM vouchers WHERE company_id = ? AND tally_guid = ?', [companyId, tallyGuid]);
          if (vRows.length > 0) {
            const voucherId = vRows[0].id;
            await conn.query('DELETE FROM voucher_entries WHERE voucher_id = ?', [voucherId]);
            for (const e of entries) {
              await conn.query(
                'INSERT INTO voucher_entries (voucher_id, ledger_name, is_deemed_positive, amount, cost_centre_name) VALUES (?, ?, ?, ?, ?)',
                [voucherId, e.ledgerName, e.isDeemedPositive ? 1 : 0, Number(e.amount || 0), e.costCentreName || null]
              );
            }
          }
        }
        count++;
      }

      await conn.query(
        'INSERT INTO sync_jobs (company_id, job_type, direction, status, total_records, processed_records) VALUES (?, ?, ?, ?, ?, ?)',
        [companyId, 'MANUAL', 'TALLY_TO_CLOUD', 'COMPLETED', count, count]
      );
      await conn.commit();
      return res.json({ status: 'OK', persisted: count, staleSkipped, conflicts });
    } catch {
      await conn.rollback().catch(() => {});
      return res.status(503).json({ error: 'CUSTOMER_DB_UNAVAILABLE', message: 'Failed to persist vouchers.' });
    } finally {
      conn.release();
    }
  });

  v1.post('/sync/push/reports', async (req, res) => {
    const { companyGuid, companyName, reportName } = req.body || {};
    if (!companyName) {
      return res.status(400).json({ error: 'VALIDATION_ERROR' });
    }
    try {
      await pool.query(
        'INSERT INTO tally_companies (company_guid, company_name, tally_version) VALUES (?, ?, ?) ON DUPLICATE KEY UPDATE company_name = VALUES(company_name)',
        [companyGuid || companyName, companyName, 'TallyPrime']
      );
      return res.json({ status: 'OK', persisted: 1, reportName: reportName || 'Report' });
    } catch {
      return res.status(503).json({ error: 'CUSTOMER_DB_UNAVAILABLE', message: 'Failed to persist report.' });
    }
  });

  v1.post('/sync/queue', async (req, res) => {
    const { companyId = 1, integrationId, recordType, payload } = req.body || {};
    if (!integrationId || !recordType || !payload) {
      return res.status(400).json({ error: 'VALIDATION_ERROR' });
    }
    try {
      const [result] = await pool.query(
        `INSERT INTO export_queue (company_id, integration_id, record_type, payload_json, status)
         VALUES (?, ?, ?, ?, 'PENDING')
         ON DUPLICATE KEY UPDATE payload_json = VALUES(payload_json), status = 'PENDING', error_code = NULL, error_message = NULL`,
        [companyId, integrationId, recordType, JSON.stringify(payload)]
      );
      return res.status(201).json({ queued: true, id: result.insertId, integrationId, recordType });
    } catch {
      return res.status(503).json({ error: 'CUSTOMER_DB_UNAVAILABLE', message: 'Failed to queue export item.' });
    }
  });

  const pullPending = (recordType) => async (_req, res) => {
    const conn = await pool.getConnection();
    try {
      await conn.beginTransaction();
      const [rows] = await conn.query(
        `SELECT id, company_id AS companyId, integration_id AS integrationId, record_type AS recordType, payload_json AS payload
         FROM export_queue
         WHERE record_type = ? AND status = 'PENDING'
         ORDER BY id ASC LIMIT 50 FOR UPDATE`,
        [recordType]
      );
      if (rows.length > 0) {
        await conn.query('UPDATE export_queue SET status = ? WHERE id IN (?)', ['PROCESSING', rows.map((r) => r.id)]);
      }
      await conn.commit();
      return res.json({ items: rows });
    } catch {
      await conn.rollback().catch(() => {});
      return res.status(503).json({ error: 'CUSTOMER_DB_UNAVAILABLE', message: `Failed to pull ${recordType.toLowerCase()}s.` });
    } finally {
      conn.release();
    }
  };

  v1.get('/sync/pull/masters', pullPending('MASTER'));
  v1.get('/sync/pull/vouchers', pullPending('VOUCHER'));

  v1.post('/sync/acknowledge', async (req, res) => {
    const { integrationIds = [], status = 'EXPORTED', errorCode = null, errorMessage = null } = req.body || {};
    if (!Array.isArray(integrationIds) || integrationIds.length === 0) {
      return res.json({ acknowledged: 0 });
    }
    try {
      const finalStatus = status === 'FAILED' ? 'FAILED' : 'EXPORTED';
      const [result] = await pool.query(
        `UPDATE export_queue
         SET status = ?, error_code = ?, error_message = ?,
             retry_count = IF(? = 'FAILED', retry_count + 1, retry_count)
         WHERE integration_id IN (?)`,
        [finalStatus, errorCode, errorMessage, finalStatus, integrationIds]
      );
      return res.json({ acknowledged: result.affectedRows, status: finalStatus });
    } catch {
      return res.status(503).json({ error: 'CUSTOMER_DB_UNAVAILABLE', message: 'Failed to acknowledge exports.' });
    }
  });

  v1.post('/sync/failures', async (req, res) => {
    const { companyId = null, errorCode = 'SYNC_ERROR', sourceModule = 'Desktop', message = 'Sync failure' } = req.body || {};
    try {
      await pool.query(
        'INSERT INTO error_logs (company_id, error_code, source_module, message) VALUES (?, ?, ?, ?)',
        [companyId, String(errorCode).slice(0, 64), String(sourceModule).slice(0, 100), String(message).slice(0, 1000)]
      );
      return res.json({ recorded: true });
    } catch {
      return res.status(503).json({ error: 'CUSTOMER_DB_UNAVAILABLE', message: 'Failed to record failure.' });
    }
  });

  const requireAdmin = (req, res, next) => {
    const token = String(req.headers['x-admin-token'] || '').trim();
    const verified = verifyAdminJwt(token, adminJwtSecret);
    if (!verified.ok) {
      return res.status(verified.status).json({ error: verified.error, message: 'Valid signed administrator token is required.' });
    }
    const { sub, tenantId: tokenTenant, companyId: tokenCompany } = verified.payload;
    if (req.customerContext?.tenantId && tokenTenant && tokenTenant !== req.customerContext.tenantId) {
      return res.status(403).json({ error: 'FORBIDDEN_TENANT', message: 'Administrator token tenant mismatch.' });
    }
    if (req.customerContext?.companyId && tokenCompany && String(tokenCompany) !== String(req.customerContext.companyId)) {
      return res.status(403).json({ error: 'FORBIDDEN_COMPANY', message: 'Administrator token company mismatch.' });
    }
    req.adminIdentity = String(sub).trim();
    return next();
  };

  v1.get('/sync/conflicts', requireAdmin, async (req, res) => {
    const { status = 'OPEN', companyId, recordType, fromDate, toDate } = req.query;
    const scopedCompanyId = req.customerContext?.companyId || companyId;
    if (req.customerContext?.companyId && companyId && String(req.customerContext.companyId) !== String(companyId)) {
      return res.status(403).json({ error: 'FORBIDDEN_COMPANY', message: 'Company identifier is not authorized.' });
    }
    const where = ['1=1'];
    const params = [];
    if (status) { where.push('resolution_status = ?'); params.push(status); }
    if (scopedCompanyId) { where.push('company_id = ?'); params.push(Number(scopedCompanyId)); }
    if (recordType) { where.push('record_type = ?'); params.push(recordType); }
    if (fromDate) { where.push('created_at >= ?'); params.push(fromDate); }
    if (toDate) { where.push('created_at <= ?'); params.push(toDate); }
    try {
      const [rows] = await pool.query(
        `SELECT id, company_id, record_type, source_record_id, tally_payload_json, cloud_payload_json, resolution_status, resolved_by, resolved_at, created_at
         FROM sync_conflicts WHERE ${where.join(' AND ')} ORDER BY id DESC LIMIT 100`,
        params
      );
      return res.json({ items: rows });
    } catch {
      return res.status(503).json({ error: 'CUSTOMER_DB_UNAVAILABLE', message: 'Failed to list conflicts.' });
    }
  });

  v1.get('/sync/conflicts/:id', requireAdmin, async (req, res) => {
    try {
      const [rows] = await pool.query(
        'SELECT id, company_id, record_type, source_record_id, tally_payload_json, cloud_payload_json, resolution_status, resolved_by, resolved_at, created_at FROM sync_conflicts WHERE id = ?',
        [Number(req.params.id)]
      );
      if (rows.length === 0) return res.status(404).json({ error: 'NOT_FOUND' });
      if (req.customerContext?.companyId && String(rows[0].company_id) !== String(req.customerContext.companyId)) {
        return res.status(403).json({ error: 'FORBIDDEN_COMPANY', message: 'Company identifier is not authorized.' });
      }
      return res.json({ conflict: rows[0] });
    } catch {
      return res.status(503).json({ error: 'CUSTOMER_DB_UNAVAILABLE' });
    }
  });

  v1.post('/sync/conflicts/:id/resolve', requireAdmin, async (req, res) => {
    const { decision, reason } = req.body || {};
    if (!['RESOLVED_TALLY', 'RESOLVED_CLOUD', 'IGNORED'].includes(decision) || !reason) {
      return res.status(400).json({ error: 'VALIDATION_ERROR', message: 'decision and reason are required.' });
    }
    const adminIdentity = req.adminIdentity;
    const conn = await pool.getConnection();
    try {
      await conn.beginTransaction();
      const [rows] = await conn.query('SELECT * FROM sync_conflicts WHERE id = ? FOR UPDATE', [Number(req.params.id)]);
      if (rows.length === 0) {
        await conn.rollback();
        return res.status(404).json({ error: 'NOT_FOUND' });
      }
      const conflict = rows[0];
      if (req.customerContext?.companyId && String(conflict.company_id) !== String(req.customerContext.companyId)) {
        await conn.rollback();
        return res.status(403).json({ error: 'FORBIDDEN_COMPANY', message: 'Company identifier is not authorized.' });
      }
      if (conflict.resolution_status !== 'OPEN') {
        await conn.rollback();
        return res.status(409).json({ error: 'CONFLICT_ALREADY_RESOLVED', status: conflict.resolution_status });
      }
      const tallyPayload = typeof conflict.tally_payload_json === 'string' ? JSON.parse(conflict.tally_payload_json) : conflict.tally_payload_json;
      const cloudPayload = typeof conflict.cloud_payload_json === 'string' ? JSON.parse(conflict.cloud_payload_json) : conflict.cloud_payload_json;

      if (decision === 'RESOLVED_TALLY' && conflict.record_type === 'LEDGER') {
        await conn.query(
          'UPDATE ledgers SET name = ?, parent_group = ?, opening_balance = ?, alter_id = ?, source_system = ? WHERE company_id = ? AND tally_guid = ?',
          [tallyPayload.name, tallyPayload.parentGroup || tallyPayload.parent || 'Sundry Debtors', Number(tallyPayload.openingBalance || 0), Number(tallyPayload.alterId || 0), 'TALLY', conflict.company_id, conflict.source_record_id]
        );
      } else if (decision === 'RESOLVED_CLOUD' && conflict.record_type === 'LEDGER') {
        await conn.query(
          'UPDATE ledgers SET name = ?, parent_group = ?, opening_balance = ?, source_system = ? WHERE company_id = ? AND tally_guid = ?',
          [cloudPayload.name, cloudPayload.parent_group || cloudPayload.parentGroup || 'Sundry Debtors', Number(cloudPayload.opening_balance ?? cloudPayload.openingBalance ?? 0), 'WEB', conflict.company_id, conflict.source_record_id]
        );
      } else if (decision === 'RESOLVED_TALLY' && conflict.record_type === 'VOUCHER') {
        const entries = tallyPayload.ledgerEntries || tallyPayload.entries || [];
        if (entries.length > 0) {
          let dr = 0; let cr = 0;
          for (const e of entries) { const a = Math.abs(Number(e.amount || 0)); if (e.isDeemedPositive) dr += a; else cr += a; }
          if (Math.abs(dr - cr) > 0.01) {
            await conn.rollback();
            return res.status(400).json({ error: 'UNBALANCED_VOUCHER', message: 'Voucher debit does not equal credit.' });
          }
        }
        await conn.query(
          'UPDATE vouchers SET voucher_number = ?, voucher_type = ?, narration = ?, total_amount = ?, alter_id = ?, source_system = ? WHERE company_id = ? AND tally_guid = ?',
          [tallyPayload.voucherNumber, tallyPayload.voucherType || 'Sales', tallyPayload.narration || null, Number(tallyPayload.totalAmount ?? tallyPayload.amount ?? 0), Number(tallyPayload.alterId || 0), 'TALLY', conflict.company_id, conflict.source_record_id]
        );
      } else if (decision === 'RESOLVED_CLOUD' && conflict.record_type === 'VOUCHER') {
        await conn.query(
          'UPDATE vouchers SET voucher_number = ?, voucher_type = ?, narration = ?, total_amount = ?, source_system = ? WHERE company_id = ? AND tally_guid = ?',
          [cloudPayload.voucher_number || cloudPayload.voucherNumber, cloudPayload.voucher_type || cloudPayload.voucherType || 'Sales', cloudPayload.narration || null, Number(cloudPayload.total_amount ?? cloudPayload.totalAmount ?? 0), 'WEB', conflict.company_id, conflict.source_record_id]
        );
      }

      await conn.query(
        'UPDATE sync_conflicts SET resolution_status = ?, resolved_by = ?, resolved_at = NOW(3) WHERE id = ?',
        [decision, `${adminIdentity} | ${decision} | ${reason}`.slice(0, 150), conflict.id]
      );
      await conn.query(
        `INSERT INTO sync_conflict_audit_logs (conflict_id, tenant_id, company_id, admin_id, previous_status, final_status, decision, reason)
         VALUES (?, ?, ?, ?, ?, ?, ?, ?)`,
        [conflict.id, req.customerContext?.tenantId || 'default', conflict.company_id, adminIdentity, conflict.resolution_status, decision, decision, reason]
      );
      await conn.commit();
      return res.json({ status: 'RESOLVED', id: conflict.id, previousStatus: 'OPEN', decision, resolvedBy: adminIdentity });
    } catch {
      await conn.rollback().catch(() => {});
      return res.status(503).json({ error: 'CUSTOMER_DB_UNAVAILABLE', message: 'Failed to resolve conflict.' });
    } finally {
      conn.release();
    }
  });

  app.use('/v1', v1);

  app.use((err, _req, res, _next) => {
    console.error('[CustomerDataAPI Error]', err?.code || err?.message || 'Unknown error');
    return res.status(500).json({ error: 'INTERNAL_SERVER_ERROR' });
  });

  return app;
}
