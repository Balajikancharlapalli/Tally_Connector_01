import crypto from 'crypto';

function hashSecret(value) {
  return crypto.createHash('sha256').update(String(value)).digest('hex');
}

export function generateLicenceKey() {
  const chars = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';
  const bytes = crypto.randomBytes(16);
  const seg = (offset) => Array.from(bytes.subarray(offset, offset + 4))
    .map((b) => chars[b % chars.length])
    .join('');
  return `FSS-${seg(0)}-${seg(4)}-${seg(8)}-${seg(12)}`;
}

export function createLicensingStore() {
  const customers = new Map(); // customerId -> { id, email, companyName, status, desktopEnabled, mobileEnabled }
  const otps = new Map(); // email -> { otpHash, attempts, expiresAt }
  const licences = new Map(); // customerId -> { licenceHash, status, expiresAt }
  const sessions = new Map(); // `${customerId}:${product}` -> { deviceId, status }
  const auditLogs = [];

  return {
    registerCustomer(email, companyName) {
      const id = customers.size + 1001;
      const customer = { id, email, companyName, status: 'PENDING', desktopEnabled: true, mobileEnabled: false };
      customers.set(id, customer);
      const otp = String(crypto.randomInt(100000, 999999));
      otps.set(email, { otpHash: hashSecret(otp), attempts: 0, expiresAt: Date.now() + 5 * 60 * 1000 });
      return { customer, otp };
    },

    verifyOtp(email, otp) {
      const rec = otps.get(email);
      if (!rec) return { ok: false, error: 'OTP_NOT_FOUND' };
      if (Date.now() > rec.expiresAt) return { ok: false, error: 'OTP_EXPIRED' };
      if (rec.attempts >= 3) return { ok: false, error: 'OTP_ATTEMPTS_EXCEEDED' };
      rec.attempts += 1;
      if (rec.otpHash !== hashSecret(otp)) return { ok: false, error: 'OTP_INVALID' };
      otps.delete(email);
      return { ok: true };
    },

    approveCustomer(customerId, adminId) {
      const c = customers.get(customerId);
      if (!c) return null;
      c.status = 'APPROVED';
      auditLogs.push({ customerId, adminId, action: 'CUSTOMER_APPROVED', at: new Date().toISOString() });
      return c;
    },

    issueLicence(customerId, adminId) {
      const c = customers.get(customerId);
      if (!c || c.status !== 'APPROVED') return { ok: false, error: 'CUSTOMER_NOT_APPROVED' };
      const plainKey = generateLicenceKey();
      licences.set(customerId, {
        licenceHash: hashSecret(plainKey),
        status: 'ACTIVE',
        expiresAt: new Date(Date.now() + 365 * 24 * 3600 * 1000).toISOString()
      });
      auditLogs.push({ customerId, adminId, action: 'LICENCE_ISSUED', at: new Date().toISOString() });
      return { ok: true, licenceKey: plainKey };
    },

    setProductAccess(customerId, desktopEnabled, mobileEnabled, adminId) {
      const c = customers.get(customerId);
      if (!c) return null;
      c.desktopEnabled = desktopEnabled;
      c.mobileEnabled = mobileEnabled;
      if (!desktopEnabled) sessions.delete(`${customerId}:DESKTOP`);
      if (!mobileEnabled) sessions.delete(`${customerId}:MOBILE`);
      auditLogs.push({ customerId, adminId, action: 'PRODUCT_ACCESS_UPDATED', desktopEnabled, mobileEnabled, at: new Date().toISOString() });
      return c;
    },

    suspendCustomer(customerId, adminId) {
      const c = customers.get(customerId);
      if (!c) return null;
      c.status = 'SUSPENDED';
      sessions.delete(`${customerId}:DESKTOP`);
      sessions.delete(`${customerId}:MOBILE`);
      auditLogs.push({ customerId, adminId, action: 'CUSTOMER_SUSPENDED', at: new Date().toISOString() });
      return c;
    },

    activateSession(customerId, productType, deviceId, transferConfirmed = false) {
      const c = customers.get(customerId);
      if (!c || c.status !== 'APPROVED') return { status: 403, error: 'CUSTOMER_NOT_ACTIVE' };
      if (productType === 'DESKTOP' && !c.desktopEnabled) return { status: 403, error: 'PRODUCT_DISABLED' };
      if (productType === 'MOBILE' && !c.mobileEnabled) return { status: 403, error: 'PRODUCT_DISABLED' };

      const key = `${customerId}:${productType}`;
      const existing = sessions.get(key);
      if (existing && existing.deviceId !== deviceId && !transferConfirmed) {
        return { status: 409, error: 'SESSION_CONFLICT', activeDeviceId: existing.deviceId };
      }

      const action = existing && existing.deviceId !== deviceId ? 'TRANSFERRED' : 'ACTIVATED';
      sessions.set(key, { deviceId, status: 'ACTIVE', activatedAt: new Date().toISOString() });
      auditLogs.push({ customerId, productType, action, fromDeviceId: existing?.deviceId || null, toDeviceId: deviceId, at: new Date().toISOString() });
      return { status: 200, active: true, productType, deviceId };
    },

    getAuditLogs: () => auditLogs,

    listCustomers(search = '', status = '', page = 1, pageSize = 20) {
      let items = Array.from(customers.values());
      if (search) {
        const q = String(search).toLowerCase();
        items = items.filter(c => String(c.id).includes(q) || c.email.toLowerCase().includes(q) || c.companyName.toLowerCase().includes(q));
      }
      if (status) {
        items = items.filter(c => c.status === status);
      }
      const p = Math.max(1, Number(page) || 1);
      const ps = Math.max(1, Math.min(100, Number(pageSize) || 20));
      return { total: items.length, page: p, pageSize: ps, items: items.slice((p - 1) * ps, p * ps) };
    },

    listSessions(customerId = null) {
      const result = [];
      for (const [k, v] of sessions.entries()) {
        const [cid, productType] = k.split(':');
        if (!customerId || Number(cid) === Number(customerId)) {
          result.push({ customerId: Number(cid), productType, deviceId: v.deviceId, status: v.status, activatedAt: v.activatedAt });
        }
      }
      return result;
    },

    revokeSession(customerId, productType, adminId) {
      const key = `${customerId}:${productType}`;
      const existing = sessions.get(key);
      if (!existing) return false;
      sessions.delete(key);
      auditLogs.push({ customerId, productType, action: 'REVOKED', fromDeviceId: existing.deviceId, adminId, at: new Date().toISOString() });
      return true;
    }
  };
}
