import crypto from 'crypto';
import { getCentralPool } from '../db/pool.js';

export class MySqlOnboardingStore {
  constructor(pool = getCentralPool()) {
    this.pool = pool;
  }

  async findCustomerByEmail(email) {
    const [rows] = await this.pool.query(
      'SELECT id, contact_email AS email FROM customers WHERE LOWER(contact_email) = ? LIMIT 1',
      [email]
    );
    return rows[0] || null;
  }

  async findCustomerBySerial(serial) {
    const [rows] = await this.pool.query(
      'SELECT id, tally_serial_number FROM customers WHERE UPPER(tally_serial_number) = ? LIMIT 1',
      [serial]
    );
    return rows[0] || null;
  }

  async createPendingCustomer({ contactName, phone, email, companyName, tallySerialNumber, location, activationHash, expiresAt }) {
    const conn = await this.pool.getConnection();
    try {
      await conn.beginTransaction();
      const customerCode = `CUST-${crypto.randomBytes(4).toString('hex').toUpperCase()}`;
      const [custRes] = await conn.query(
        `INSERT INTO customers (customer_code, company_name, contact_name, contact_email, contact_phone, tally_serial_number, location, status)
         VALUES (?, ?, ?, ?, ?, ?, ?, 'PENDING')`,
        [customerCode, companyName, contactName, email, phone, tallySerialNumber, location]
      );
      const customerId = custRes.insertId;
      await conn.query(
        `INSERT INTO customer_activations (customer_id, serial_number, email, activation_hash, stage, status, expires_at)
         VALUES (?, ?, ?, ?, 'AWAITING_INITIAL_ACTIVATION', 'PENDING', ?)`,
        [customerId, tallySerialNumber, email, activationHash, expiresAt]
      );
      await conn.commit();
      return { customerId, registrationRef: customerCode };
    } catch (err) {
      await conn.rollback().catch(() => {});
      throw err;
    } finally {
      conn.release();
    }
  }

  async consumeActivationKey({ serialNumber, activationHash }) {
    const conn = await this.pool.getConnection();
    try {
      await conn.beginTransaction();
      const [rows] = await conn.query(
        `SELECT ca.id AS act_id, ca.customer_id, ca.activation_hash, ca.stage, ca.status AS act_status, ca.expires_at,
                c.id, c.contact_name AS contactName, c.company_name AS companyName, c.contact_email AS email,
                c.contact_phone AS phone, c.location, c.status AS cust_status,
                COALESCE(pa.desktop_enabled, 1) AS desktop_enabled
         FROM customer_activations ca
         JOIN customers c ON c.id = ca.customer_id
         LEFT JOIN product_access pa ON pa.customer_id = c.id
         WHERE ca.serial_number = ? FOR UPDATE`,
        [serialNumber]
      );
      if (rows.length === 0) { await conn.rollback(); return { ok: false, status: 404, error: 'SERIAL_NOT_FOUND' }; }
      const r = rows[0];
      if (r.cust_status === 'SUSPENDED' || r.cust_status === 'REVOKED') { await conn.rollback(); return { ok: false, status: 403, error: 'CUSTOMER_SUSPENDED' }; }
      if (!r.desktop_enabled) { await conn.rollback(); return { ok: false, status: 403, error: 'DESKTOP_ACCESS_DISABLED' }; }

      const [licRows] = await conn.query(
        'SELECT id, status, expires_at FROM licences WHERE customer_id = ? ORDER BY id DESC LIMIT 1 FOR UPDATE',
        [r.customer_id]
      );
      if (licRows.length > 0) {
        const lic = licRows[0];
        if (lic.status === 'SUSPENDED' || lic.status === 'REVOKED') {
          await conn.rollback();
          return { ok: false, status: 403, error: 'LICENCE_SUSPENDED_OR_REVOKED' };
        }
        if (lic.status !== 'ACTIVE' || (lic.expires_at && new Date() > new Date(lic.expires_at))) {
          await conn.rollback();
          return { ok: false, status: 403, error: 'LICENCE_EXPIRED_OR_INACTIVE' };
        }
      }

      if (r.stage !== 'AWAITING_INITIAL_ACTIVATION') { await conn.rollback(); return { ok: false, status: 409, error: 'ACTIVATION_KEY_ALREADY_USED' }; }
      if (r.activation_hash !== activationHash) { await conn.rollback(); return { ok: false, status: 401, error: 'INVALID_ACTIVATION_KEY' }; }

      const [upd] = await conn.query(
        `UPDATE customer_activations SET stage = 'ACTIVATED', status = 'COMPLETED', verified_at = NOW(3), unlocked_at = NOW(3)
         WHERE id = ? AND stage = 'AWAITING_INITIAL_ACTIVATION'`,
        [r.act_id]
      );
      if (upd.affectedRows !== 1) { await conn.rollback(); return { ok: false, status: 409, error: 'ACTIVATION_KEY_ALREADY_USED' }; }

      await conn.query(
        `UPDATE customers SET status = 'APPROVED' WHERE id = ? AND status = 'PENDING'`,
        [r.customer_id]
      );
      await conn.query(
        `INSERT INTO product_access (customer_id, desktop_enabled) VALUES (?, 1)
         ON DUPLICATE KEY UPDATE desktop_enabled = desktop_enabled`,
        [r.customer_id]
      );
      if (licRows.length === 0) {
        const licenceKey = `LIC-${crypto.randomBytes(8).toString('hex').toUpperCase()}`;
        const expiresAt = new Date(Date.now() + 365 * 24 * 60 * 60 * 1000);
        await conn.query(
          `INSERT INTO licences (customer_id, licence_key, status, expires_at) VALUES (?, ?, 'ACTIVE', ?)`,
          [r.customer_id, licenceKey, expiresAt]
        );
      }

      await conn.commit();
      return { ok: true, customer: r };
    } catch (err) {
      await conn.rollback().catch(() => {});
      throw err;
    } finally {
      conn.release();
    }
  }

  async savePasswordSetupToken({ customerId, tokenHash, expiresAt }) {
    await this.pool.query(
      'INSERT INTO password_setup_tokens (customer_id, token_hash, expires_at) VALUES (?, ?, ?)',
      [customerId, tokenHash, expiresAt]
    );
  }

  async consumePasswordSetupToken({ tokenHash, passwordHash }) {
    const conn = await this.pool.getConnection();
    try {
      await conn.beginTransaction();
      const [rows] = await conn.query(
        'SELECT id, customer_id, expires_at, used_at FROM password_setup_tokens WHERE token_hash = ? FOR UPDATE',
        [tokenHash]
      );
      if (rows.length === 0 || rows[0].used_at) { await conn.rollback(); return { ok: false, status: 400, error: 'INVALID_OR_USED_TOKEN' }; }
      if (new Date() > new Date(rows[0].expires_at)) { await conn.rollback(); return { ok: false, status: 410, error: 'TOKEN_EXPIRED' }; }

      await conn.query('UPDATE password_setup_tokens SET used_at = NOW(3) WHERE id = ?', [rows[0].id]);
      const [custRows] = await conn.query('SELECT id, contact_email, contact_name FROM customers WHERE id = ? LIMIT 1', [rows[0].customer_id]);
      if (custRows.length === 0) { await conn.rollback(); return { ok: false, status: 404, error: 'CUSTOMER_NOT_FOUND' }; }
      const cust = custRows[0];

      await conn.query(
        `INSERT INTO users (customer_id, email, password_hash, full_name, role, is_active)
         VALUES (?, ?, ?, ?, 'CUSTOMER_ADMIN', 1)
         ON DUPLICATE KEY UPDATE password_hash = VALUES(password_hash), is_active = 1`,
        [cust.id, cust.contact_email.toLowerCase(), passwordHash, cust.contact_name || cust.contact_email]
      );
      await conn.commit();
      return { ok: true, status: 200 };
    } catch (err) {
      await conn.rollback().catch(() => {});
      throw err;
    } finally {
      conn.release();
    }
  }

  async findConnectorUser(email) {
    const [rows] = await this.pool.query(
      `SELECT u.id, u.customer_id AS customerId, u.email, u.password_hash AS passwordHash,
              u.failed_login_attempts AS failedAttempts, u.locked_until AS lockedUntil,
              c.company_name AS companyName, c.status AS customerStatus,
              COALESCE(pa.desktop_enabled, 1) AS desktopEnabled,
              EXISTS(SELECT 1 FROM licences l WHERE l.customer_id = c.id AND l.status = 'ACTIVE' AND l.expires_at > NOW(3)) AS hasActiveLicence
       FROM users u
       JOIN customers c ON c.id = u.customer_id
       LEFT JOIN product_access pa ON pa.customer_id = c.id
       WHERE LOWER(u.email) = ? LIMIT 1`,
      [email]
    );
    return rows[0] || null;
  }

  async recordFailedLogin(userId) {
    await this.pool.query(
      `UPDATE users
       SET failed_login_attempts = failed_login_attempts + 1,
           locked_until = IF(failed_login_attempts + 1 >= 5, DATE_ADD(NOW(3), INTERVAL 15 MINUTE), locked_until)
       WHERE id = ?`,
      [userId]
    );
  }

  async resetFailedLogin(userId) {
    await this.pool.query('UPDATE users SET failed_login_attempts = 0, locked_until = NULL WHERE id = ?', [userId]);
  }

  async createActiveSession({ customerId, tokenHash }) {
    await this.pool.query(
      `INSERT INTO active_sessions (customer_id, product_type, device_id, session_token_hash, status)
       VALUES (?, 'DESKTOP', 'WIN-CONNECTOR-1', ?, 'ACTIVE')`,
      [customerId, tokenHash]
    );
  }

  async findPendingActivationByEmail(email) {
    const [rows] = await this.pool.query(
      `SELECT ca.id AS act_id, ca.serial_number AS serialNumber, c.contact_name AS contactName, c.company_name AS companyName
       FROM customer_activations ca
       JOIN customers c ON c.id = ca.customer_id
       WHERE LOWER(ca.email) = ? AND ca.stage = 'AWAITING_INITIAL_ACTIVATION'
       ORDER BY ca.id DESC LIMIT 1`,
      [email]
    );
    return rows[0] || null;
  }

  async refreshActivationKey({ email, activationHash, expiresAt }) {
    const [rows] = await this.pool.query(
      `SELECT ca.id AS act_id, ca.serial_number AS serialNumber, c.contact_name AS contactName, c.company_name AS companyName
       FROM customer_activations ca
       JOIN customers c ON c.id = ca.customer_id
       WHERE LOWER(ca.email) = ? AND ca.stage = 'AWAITING_INITIAL_ACTIVATION'
       ORDER BY ca.id DESC LIMIT 1`,
      [email]
    );
    if (rows.length === 0) return null;
    await this.pool.query(
      'UPDATE customer_activations SET activation_hash = ?, expires_at = ? WHERE id = ?',
      [activationHash, expiresAt, rows[0].act_id]
    );
    return rows[0];
  }
}
