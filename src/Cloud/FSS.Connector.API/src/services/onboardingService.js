import crypto from 'crypto';

function hashSecret(value) {
  return crypto.createHash('sha256').update(String(value)).digest('hex');
}

export function hashPassword(password) {
  const salt = crypto.randomBytes(16).toString('hex');
  const derived = crypto.scryptSync(String(password), salt, 64).toString('hex');
  return `scrypt$${salt}$${derived}`;
}

export function verifyPassword(password, storedHash) {
  if (!storedHash || !storedHash.startsWith('scrypt$')) return false;
  const parts = storedHash.split('$');
  if (parts.length !== 3) return false;
  const [, salt, expectedHex] = parts;
  const derived = crypto.scryptSync(String(password), salt, 64);
  const expected = Buffer.from(expectedHex, 'hex');
  if (derived.length !== expected.length) return false;
  return crypto.timingSafeEqual(derived, expected);
}

export class OnboardingService {
  constructor({ store, sendEmail, baseUrl = 'https://tally.friendssoftwaresolutions.in', issueJwt }) {
    this.store = store;
    this.sendEmail = sendEmail;
    this.baseUrl = String(baseUrl).replace(/\/+$/, '');
    this.issueJwt = issueJwt;
    this._resendLocks = new Map();
  }

  async registerCustomer({ contactName, phone, email, companyName, location }) {
    const name = String(contactName || '').trim();
    const ph = String(phone || '').trim();
    const em = String(email || '').trim().toLowerCase();
    const comp = String(companyName || '').trim();
    const loc = String(location || '').trim();

    if (!name || !ph || !em || !comp || !loc) {
      return { ok: false, status: 400, error: 'MISSING_REQUIRED_FIELDS' };
    }
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(em)) {
      return { ok: false, status: 400, error: 'INVALID_EMAIL' };
    }
    if (!/^[+\d][\d\s-]{6,18}$/.test(ph)) {
      return { ok: false, status: 400, error: 'INVALID_PHONE' };
    }

    const existingEmail = await this.store.findCustomerByEmail(em);
    if (existingEmail) return { ok: false, status: 409, error: 'DUPLICATE_EMAIL' };

    let serial = '';
    for (let i = 0; i < 5; i++) {
      const candidate = `FSS-SN-${crypto.randomBytes(4).toString('hex').toUpperCase()}`;
      const exists = await this.store.findCustomerBySerial(candidate);
      if (!exists) {
        serial = candidate;
        break;
      }
    }
    if (!serial) {
      return { ok: false, status: 500, error: 'SERIAL_GENERATION_FAILED' };
    }

    const activationKey = `ACT-${crypto.randomBytes(12).toString('hex').toUpperCase()}`;
    const activationHash = hashSecret(activationKey);
    const expiresAt = new Date(Date.now() + 15 * 60 * 1000);

    const created = await this.store.createPendingCustomer({
      contactName: name,
      phone: ph,
      email: em,
      companyName: comp,
      tallySerialNumber: serial,
      location: loc,
      activationHash,
      expiresAt
    });

    let emailStatus = 'EMAIL_NOT_CONFIGURED';
    if (this.sendEmail) {
      try {
        const emailRes = await this.sendEmail({
          to: em,
          subject: 'Welcome to FSS Tally Connector — FSS Serial Number & Activation Key',
          text: [
            `Hello ${name},`,
            `Company: ${comp}`,
            `Registered Email: ${em}`,
            `FSS Serial Number: ${serial}`,
            `Registration Reference: ${created.registrationRef}`,
            `Activation Key: ${activationKey}`,
            `Note: Your account is currently PENDING administrator approval.`,
            `Once approved, open the FSS Tally Connector Desktop app and enter your FSS Serial Number and Activation Key to continue.`
          ].join('\n')
        });
        emailStatus = (emailRes && emailRes.sent === false) ? 'EMAIL_FAILED' : 'ACCEPTED_BY_SMTP';
      } catch {
        emailStatus = 'EMAIL_FAILED';
      }
    }

    return {
      ok: true,
      status: 201,
      customerId: created.customerId,
      registrationRef: created.registrationRef,
      statusLabel: 'PENDING',
      emailStatus
    };
  }

  async resendWelcomeEmail({ email }) {
    const em = String(email || '').trim().toLowerCase();
    if (!em || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(em)) {
      return { ok: false, status: 400, error: 'INVALID_EMAIL' };
    }
    if (!this.store.refreshActivationKey) {
      return { ok: false, status: 501, error: 'RESEND_NOT_SUPPORTED' };
    }
    if (!this.sendEmail) {
      return { ok: false, status: 503, error: 'SMTP_NOT_CONFIGURED' };
    }
    if (this._resendLocks.has(em)) {
      return { ok: false, status: 409, error: 'RESEND_IN_PROGRESS' };
    }

    this._resendLocks.set(em, true);
    try {
      const rec = this.store.findPendingActivationByEmail
        ? await this.store.findPendingActivationByEmail(em)
        : null;
      if (this.store.findPendingActivationByEmail && !rec) {
        return { ok: false, status: 404, error: 'PENDING_ACTIVATION_NOT_FOUND' };
      }

      const activationKey = `ACT-${crypto.randomBytes(12).toString('hex').toUpperCase()}`;
      const activationHash = hashSecret(activationKey);
      const expiresAt = new Date(Date.now() + 15 * 60 * 1000);

      let emailRes;
      try {
        emailRes = await this.sendEmail({
          to: em,
          subject: 'Welcome to FSS Tally Connector — FSS Serial Number & Activation Key',
          text: [
            `Hello ${rec?.contactName || 'Customer'},`,
            `Company: ${rec?.companyName || ''}`,
            `Registered Email: ${em}`,
            ...(rec?.serialNumber ? [`FSS Serial Number: ${rec.serialNumber}`] : []),
            `Activation Key: ${activationKey}`,
            `Note: Your account is currently PENDING administrator approval.`
          ].join('\n')
        });
      } catch {
        return { ok: false, status: 502, error: 'WELCOME_EMAIL_DELIVERY_FAILED' };
      }

      if (!emailRes || emailRes.sent === false || emailRes.ok === false) {
        return { ok: false, status: 502, error: 'WELCOME_EMAIL_DELIVERY_FAILED' };
      }

      try {
        const updated = await this.store.refreshActivationKey({ email: em, activationHash, expiresAt });
        if (!updated) {
          return { ok: false, status: 404, error: 'PENDING_ACTIVATION_NOT_FOUND' };
        }
      } catch {
        return { ok: false, status: 500, error: 'ACTIVATION_PERSISTENCE_FAILED' };
      }

      return { ok: true, status: 200, emailStatus: 'ACCEPTED_BY_SMTP' };
    } finally {
      this._resendLocks.delete(em);
    }
  }

  async verifySerialAndUnlock({ serialNumber, activationKey }) {
    const serial = String(serialNumber || '').trim().toUpperCase();
    const key = String(activationKey || '').trim();
    if (!serial || !key) return { ok: false, status: 400, error: 'MISSING_SERIAL_OR_KEY' };

    const keyHash = hashSecret(key);
    const result = await this.store.consumeActivationKey({ serialNumber: serial, activationHash: keyHash });
    if (!result.ok) return result;

    const rawSetupToken = crypto.randomBytes(24).toString('hex');
    const setupTokenHash = hashSecret(rawSetupToken);
    const setupExpiresAt = new Date(Date.now() + 30 * 60 * 1000);

    await this.store.savePasswordSetupToken({
      customerId: result.customer.id,
      tokenHash: setupTokenHash,
      expiresAt: setupExpiresAt
    });

    const setupLink = `${this.baseUrl}/setup-password?token=${encodeURIComponent(rawSetupToken)}`;
    if (this.sendEmail) {
      await this.sendEmail({
        to: result.customer.email,
        subject: 'FSS Tally Connector — Serial Number Unlocked & Password Setup',
        text: [
          `Customer Name: ${result.customer.contactName}`,
          `Company Name: ${result.customer.companyName}`,
          `Tally Serial Number: ${serial}`,
          `Status: Serial Number Unlocked`,
          `Connector ID: ${result.customer.email}`,
          `Phone: ${result.customer.phone}`,
          `Location: ${result.customer.location}`,
          `Set your password using this single-use HTTPS link (expires in 30 minutes): ${setupLink}`
        ].join('\n')
      });
    }

    return { ok: true, status: 200, unlocked: true, connectorId: result.customer.email, setupToken: rawSetupToken };
  }

  async setupPassword({ token, password }) {
    const rawToken = String(token || '').trim();
    const pwd = String(password || '');
    if (!rawToken || pwd.length < 8) {
      return { ok: false, status: 400, error: 'INVALID_TOKEN_OR_WEAK_PASSWORD' };
    }
    const tokenHash = hashSecret(rawToken);
    const passwordHash = hashPassword(pwd);
    return this.store.consumePasswordSetupToken({ tokenHash, passwordHash });
  }

  async loginConnector({ connectorId, password }) {
    const email = String(connectorId || '').trim().toLowerCase();
    const pwd = String(password || '');
    if (!email || !pwd) return { ok: false, status: 400, error: 'MISSING_CREDENTIALS' };

    const user = await this.store.findConnectorUser(email);
    if (!user) return { ok: false, status: 401, error: 'INVALID_CREDENTIALS' };
    if (user.lockedUntil && new Date(user.lockedUntil) > new Date()) {
      return { ok: false, status: 429, error: 'ACCOUNT_LOCKED' };
    }
    if (!verifyPassword(pwd, user.passwordHash)) {
      await this.store.recordFailedLogin(user.id);
      return { ok: false, status: 401, error: 'INVALID_CREDENTIALS' };
    }
    if (user.customerStatus === 'SUSPENDED') return { ok: false, status: 403, error: 'CUSTOMER_SUSPENDED' };
    if (user.customerStatus !== 'APPROVED') return { ok: false, status: 403, error: 'CUSTOMER_NOT_APPROVED' };
    if (!user.desktopEnabled) return { ok: false, status: 403, error: 'DESKTOP_ACCESS_DISABLED' };
    if (!user.hasActiveLicence) return { ok: false, status: 403, error: 'LICENCE_INACTIVE' };

    await this.store.resetFailedLogin(user.id);
    const token = this.issueJwt({
      sub: String(user.id),
      customerId: String(user.customerId),
      email,
      role: 'CUSTOMER_ADMIN'
    });
    await this.store.createActiveSession({
      customerId: user.customerId,
      tokenHash: hashSecret(token)
    });

    return {
      ok: true,
      status: 200,
      token,
      connectorId: email,
      companyName: user.companyName,
      licenceStatus: 'ACTIVE'
    };
  }
}
