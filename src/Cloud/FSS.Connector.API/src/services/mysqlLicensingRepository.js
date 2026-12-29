import crypto from 'crypto';
import { getCentralPool } from '../db/pool.js';
import { generateLicenceKey } from './licensingService.js';

function hashSecret(value) {
  return crypto.createHash('sha256').update(String(value)).digest('hex');
}

export class MySqlLicensingRepository {
  constructor(pool = getCentralPool()) {
    this.pool = pool;
  }

  async approveCustomer(customerId, adminId) {
    const conn = await this.pool.getConnection();
    try {
      await conn.beginTransaction();
      await conn.query('UPDATE customers SET status = ? WHERE id = ?', ['APPROVED', customerId]);
      await conn.query(
        'INSERT INTO product_access (customer_id, desktop_enabled, mobile_enabled) VALUES (?, 1, 0) ON DUPLICATE KEY UPDATE customer_id = customer_id',
        [customerId]
      );
      await conn.query(
        'INSERT INTO audit_logs (customer_id, user_id, action, resource_type, resource_id) VALUES (?, ?, ?, ?, ?)',
        [customerId, adminId, 'CUSTOMER_APPROVED', 'customer', String(customerId)]
      );
      await conn.commit();
      return { id: customerId, status: 'APPROVED' };
    } catch (err) {
      await conn.rollback();
      throw err;
    } finally {
      conn.release();
    }
  }

  async suspendCustomer(customerId, adminId) {
    const conn = await this.pool.getConnection();
    try {
      await conn.beginTransaction();
      await conn.query('UPDATE customers SET status = ? WHERE id = ?', ['SUSPENDED', customerId]);
      await conn.query('UPDATE active_sessions SET status = ? WHERE customer_id = ? AND status = ?', ['REVOKED', customerId, 'ACTIVE']);
      await conn.query(
        'INSERT INTO audit_logs (customer_id, user_id, action, resource_type, resource_id) VALUES (?, ?, ?, ?, ?)',
        [customerId, adminId, 'CUSTOMER_SUSPENDED', 'customer', String(customerId)]
      );
      await conn.commit();
      return { id: customerId, status: 'SUSPENDED' };
    } catch (err) {
      await conn.rollback();
      throw err;
    } finally {
      conn.release();
    }
  }

  async issueLicence(customerId, adminId) {
    const plainKey = generateLicenceKey();
    const keyHash = hashSecret(plainKey);
    const expiresAt = new Date(Date.now() + 365 * 24 * 3600 * 1000);
    const conn = await this.pool.getConnection();
    try {
      await conn.beginTransaction();
      await conn.query(
        'INSERT INTO licences (customer_id, licence_key, status, expires_at) VALUES (?, ?, ?, ?)',
        [customerId, keyHash, 'ACTIVE', expiresAt]
      );
      await conn.query(
        'INSERT INTO audit_logs (customer_id, user_id, action, resource_type, resource_id) VALUES (?, ?, ?, ?, ?)',
        [customerId, adminId, 'LICENCE_ISSUED', 'licence', String(customerId)]
      );
      await conn.commit();
      return { ok: true, licenceKey: plainKey, expiresAt: expiresAt.toISOString() };
    } catch (err) {
      await conn.rollback();
      throw err;
    } finally {
      conn.release();
    }
  }
}
