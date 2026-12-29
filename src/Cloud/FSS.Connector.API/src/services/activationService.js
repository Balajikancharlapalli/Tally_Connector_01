import crypto from 'crypto';

function hashSecret(value) {
  return crypto.createHash('sha256').update(String(value)).digest('hex');
}

function randomCode(bytes = 12) {
  return crypto.randomBytes(bytes).toString('hex').toUpperCase();
}

export function createActivationStore(licensingStore) {
  const activations = new Map(); // serialNumber -> { serialNumber, customerId, email, activationHash, unlockHash, stage, status, expiresAt, createdAt }
  const emailThrottle = new Map(); // email -> lastSentAt

  return {
    requestActivation(email) {
      if (!email || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) {
        return { ok: false, status: 400, error: 'INVALID_EMAIL' };
      }

      const last = emailThrottle.get(email) || 0;
      if (Date.now() - last < 30 * 1000) {
        return { ok: false, status: 429, error: 'ACTIVATION_THROTTLED' };
      }

      const customerList = licensingStore.listCustomers(email, '', 1, 10).items;
      const customer = customerList.find(c => c.email.toLowerCase() === email.toLowerCase());
      if (!customer) return { ok: false, status: 404, error: 'CUSTOMER_NOT_FOUND' };
      if (customer.status === 'SUSPENDED') return { ok: false, status: 403, error: 'CUSTOMER_SUSPENDED' };
      if (customer.status !== 'APPROVED') return { ok: false, status: 403, error: 'CUSTOMER_NOT_APPROVED' };
      if (!customer.desktopEnabled) return { ok: false, status: 403, error: 'PRODUCT_DISABLED' };

      const serialNumber = `FSS-SN-${randomCode(4)}`;
      const activationKey = `ACT-${randomCode(8)}`;
      const rec = {
        serialNumber,
        customerId: customer.id,
        email: customer.email,
        activationHash: hashSecret(activationKey),
        unlockHash: null,
        stage: 'AWAITING_INITIAL_ACTIVATION',
        status: 'PENDING',
        expiresAt: Date.now() + 15 * 60 * 1000,
        createdAt: new Date().toISOString()
      };
      activations.set(serialNumber, rec);
      emailThrottle.set(email, Date.now());

      return { ok: true, status: 201, serialNumber, activationKey, email: customer.email };
    },

    verifyActivationKey(serialNumber, activationKey) {
      const rec = activations.get(serialNumber);
      if (!rec) return { ok: false, status: 404, error: 'SERIAL_NOT_FOUND' };
      if (rec.status === 'REVOKED') return { ok: false, status: 403, error: 'ACTIVATION_REVOKED' };
      if (rec.stage !== 'AWAITING_INITIAL_ACTIVATION') return { ok: false, status: 409, error: 'ACTIVATION_KEY_ALREADY_USED' };
      if (Date.now() > rec.expiresAt) {
        rec.status = 'EXPIRED';
        return { ok: false, status: 410, error: 'ACTIVATION_KEY_EXPIRED' };
      }
      if (rec.activationHash !== hashSecret(activationKey)) {
        return { ok: false, status: 401, error: 'INVALID_ACTIVATION_KEY' };
      }

      const unlockKey = `UNL-${randomCode(8)}`;
      rec.unlockHash = hashSecret(unlockKey);
      rec.stage = 'AWAITING_UNLOCK_VERIFICATION';
      rec.expiresAt = Date.now() + 15 * 60 * 1000;

      return { ok: true, status: 200, serialNumber, connectorId: rec.email, unlockKey };
    },

    completeUnlock(connectorId, unlockKey, deviceId = 'WIN-CONNECTOR-1') {
      const rec = Array.from(activations.values()).find(a => a.email.toLowerCase() === String(connectorId).toLowerCase() && a.stage === 'AWAITING_UNLOCK_VERIFICATION');
      if (!rec) return { ok: false, status: 404, error: 'UNLOCK_NOT_FOUND' };
      if (rec.status === 'REVOKED') return { ok: false, status: 403, error: 'ACTIVATION_REVOKED' };
      if (Date.now() > rec.expiresAt) {
        rec.status = 'EXPIRED';
        return { ok: false, status: 410, error: 'UNLOCK_KEY_EXPIRED' };
      }
      if (rec.unlockHash !== hashSecret(unlockKey)) {
        return { ok: false, status: 401, error: 'INVALID_UNLOCK_KEY' };
      }

      const sessionRes = licensingStore.activateSession(rec.customerId, 'DESKTOP', deviceId, false);
      if (sessionRes.status !== 200) {
        return { ok: false, status: sessionRes.status, error: sessionRes.error };
      }

      rec.stage = 'ACTIVATED';
      rec.status = 'COMPLETED';
      rec.unlockHash = null; // single-use consumed

      return { ok: true, status: 200, customerId: rec.customerId, email: rec.email, serialNumber: rec.serialNumber, deviceId };
    },

    listActivations() {
      return Array.from(activations.values()).map(a => ({
        serialNumber: a.serialNumber,
        customerId: a.customerId,
        email: a.email,
        stage: a.stage,
        status: a.status,
        expiresAt: new Date(a.expiresAt).toISOString(),
        createdAt: a.createdAt
      }));
    },

    revokeActivation(serialNumber) {
      const rec = activations.get(serialNumber);
      if (!rec) return false;
      rec.status = 'REVOKED';
      rec.stage = 'REVOKED';
      return true;
    }
  };
}
