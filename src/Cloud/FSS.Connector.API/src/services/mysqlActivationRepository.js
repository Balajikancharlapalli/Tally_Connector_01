import crypto from 'crypto';
import { getCentralPool } from '../db/pool.js';

function hashSecret(value) {
  return crypto.createHash('sha256').update(String(value)).digest('hex');
}

function randomCode(bytes = 12) {
  return crypto.randomBytes(bytes).toString('hex').toUpperCase();
}

export class MySqlActivationRepository {
  constructor(pool = getCentralPool()) {
    this.pool = pool;
  }

  async requestActivation(email) {
    const normalized = String(email || '').trim().toLowerCase();
    const [rows] = await this.pool.query(
      `SELECT c.id, c.contact_email AS email, c.status, COALESCE(pa.desktop_enabled, 1) AS desktop_enabled
       FROM customers c
       LEFT JOIN product_access pa ON pa.customer_id = c.id
       WHERE LOWER(c.contact_email) = ? LIMIT 1`,
      [normalized]
    );
    if (rows.length === 0) return { ok: false, status: 404, error: 'CUSTOMER_NOT_FOUND' };
    const cust = rows[0];
    if (cust.status === 'SUSPENDED') return { ok: false, status: 403, error: 'CUSTOMER_SUSPENDED' };
    if (cust.status !== 'APPROVED') return { ok: false, status: 403, error: 'CUSTOMER_NOT_APPROVED' };
    if (!cust.desktop_enabled) return { ok: false, status: 403, error: 'PRODUCT_DISABLED' };

    const serialNumber = `FSS-SN-${randomCode(4)}`;
    const activationKey = `ACT-${randomCode(8)}`;
    const expiresAt = new Date(Date.now() + 15 * 60 * 1000);

    await this.pool.query(
      `INSERT INTO customer_activations (customer_id, serial_number, email, activation_hash, stage, status, expires_at)
       VALUES (?, ?, ?, ?, 'AWAITING_INITIAL_ACTIVATION', 'PENDING', ?)`,
      [cust.id, serialNumber, normalized, hashSecret(activationKey), expiresAt]
    );

    return { ok: true, status: 201, serialNumber, activationKey, email: normalized };
  }

  async verifyActivationKey(serialNumber, activationKey) {
    const conn = await this.pool.getConnection();
    try {
      await conn.beginTransaction();
      const [rows] = await conn.query(
        'SELECT id, email, activation_hash, stage, status, expires_at FROM customer_activations WHERE serial_number = ? FOR UPDATE',
        [serialNumber]
      );
      if (rows.length === 0) { await conn.rollback(); return { ok: false, status: 404, error: 'SERIAL_NOT_FOUND' }; }
      const rec = rows[0];
      if (rec.status === 'REVOKED') { await conn.rollback(); return { ok: false, status: 403, error: 'ACTIVATION_REVOKED' }; }
      if (rec.stage !== 'AWAITING_INITIAL_ACTIVATION') { await conn.rollback(); return { ok: false, status: 409, error: 'ACTIVATION_KEY_ALREADY_USED' }; }
      if (new Date() > new Date(rec.expires_at)) { await conn.rollback(); return { ok: false, status: 410, error: 'ACTIVATION_KEY_EXPIRED' }; }
      if (rec.activation_hash !== hashSecret(activationKey)) { await conn.rollback(); return { ok: false, status: 401, error: 'INVALID_ACTIVATION_KEY' }; }

      const unlockKey = `UNL-${randomCode(8)}`;
      const unlockExpires = new Date(Date.now() + 15 * 60 * 1000);
      const [updRes] = await conn.query(
        `UPDATE customer_activations SET unlock_hash = ?, stage = 'AWAITING_UNLOCK_VERIFICATION', verified_at = NOW(3), expires_at = ?
         WHERE id = ? AND stage = 'AWAITING_INITIAL_ACTIVATION'`,
        [hashSecret(unlockKey), unlockExpires, rec.id]
      );
      if (updRes.affectedRows !== 1) { await conn.rollback(); return { ok: false, status: 409, error: 'ACTIVATION_KEY_ALREADY_USED' }; }
      await conn.commit();
      return { ok: true, status: 200, serialNumber, connectorId: rec.email, unlockKey };
    } catch (err) {
      await conn.rollback();
      throw err;
    } finally {
      conn.release();
    }
  }

  async completeUnlock(connectorId, unlockKey, deviceId = 'WIN-CONNECTOR-1') {
    const normalized = String(connectorId || '').trim().toLowerCase();
    const maxAttempts = 3;

    for (let attempt = 1; attempt <= maxAttempts; attempt++) {
      const conn = await this.pool.getConnection();
      try {
        // Non-locking lookup by (email, stage) avoids InnoDB gap/next-key locks on idx_ca_email_stage
        const [candidates] = await conn.query(
          `SELECT id FROM customer_activations
           WHERE email = ? AND stage = 'AWAITING_UNLOCK_VERIFICATION'
           ORDER BY id DESC LIMIT 1`,
          [normalized]
        );
        if (candidates.length === 0) {
          return { ok: false, status: 404, error: 'UNLOCK_NOT_FOUND' };
        }
        const targetId = candidates[0].id;

        await conn.beginTransaction();
        // Deterministic single-row lock by PRIMARY KEY
        const [rows] = await conn.query(
          `SELECT id, customer_id, serial_number, email, unlock_hash, stage, status, expires_at
           FROM customer_activations
           WHERE id = ? FOR UPDATE`,
          [targetId]
        );
        if (rows.length === 0) { await conn.rollback(); return { ok: false, status: 404, error: 'UNLOCK_NOT_FOUND' }; }
        const rec = rows[0];
        if (rec.status === 'REVOKED') { await conn.rollback(); return { ok: false, status: 403, error: 'ACTIVATION_REVOKED' }; }
        if (rec.stage !== 'AWAITING_UNLOCK_VERIFICATION') { await conn.rollback(); return { ok: false, status: 409, error: 'UNLOCK_KEY_ALREADY_USED' }; }
        if (new Date() > new Date(rec.expires_at)) { await conn.rollback(); return { ok: false, status: 410, error: 'UNLOCK_KEY_EXPIRED' }; }
        if (rec.unlock_hash !== hashSecret(unlockKey)) { await conn.rollback(); return { ok: false, status: 401, error: 'INVALID_UNLOCK_KEY' }; }

        const [updRes] = await conn.query(
          `UPDATE customer_activations SET unlock_hash = NULL, stage = 'ACTIVATED', status = 'COMPLETED', unlocked_at = NOW(3)
           WHERE id = ? AND stage = 'AWAITING_UNLOCK_VERIFICATION'`,
          [rec.id]
        );
        if (updRes.affectedRows !== 1) { await conn.rollback(); return { ok: false, status: 409, error: 'UNLOCK_KEY_ALREADY_USED' }; }
        await conn.query(
          `INSERT INTO active_sessions (customer_id, product_type, device_id, session_token_hash, status)
           VALUES (?, 'DESKTOP', ?, ?, 'ACTIVE')`,
          [rec.customer_id, deviceId, hashSecret(`${rec.serialNumber}:${deviceId}`)]
        );
        await conn.commit();
        return { ok: true, status: 200, customerId: rec.customer_id, email: rec.email, serialNumber: rec.serial_number, deviceId };
      } catch (err) {
        await conn.rollback().catch(() => {});
        const isTransient = err && (err.code === 'ER_LOCK_DEADLOCK' || err.code === 'ER_LOCK_WAIT_TIMEOUT' || err.errno === 1213 || err.errno === 1205);
        if (isTransient && attempt < maxAttempts) {
          continue;
        }
        throw err;
      } finally {
        conn.release();
      }
    }
  }
}
