import test from 'node:test';
import assert from 'node:assert/strict';
import crypto from 'node:crypto';
import { OnboardingService, verifyPassword } from '../src/services/onboardingService.js';

function createInMemoryOnboardingStore() {
  let seq = 1;
  const customers = new Map();
  const activations = new Map();
  const setupTokens = new Map();
  const users = new Map();
  const sessions = [];

  return {
    customers,
    activations,
    setupTokens,
    users,
    sessions,
    async findCustomerByEmail(email) {
      return [...customers.values()].find((c) => c.email === email) || null;
    },
    async findCustomerBySerial(serial) {
      return [...customers.values()].find((c) => c.tallySerialNumber === serial) || null;
    },
    async createPendingCustomer({ contactName, phone, email, companyName, tallySerialNumber, location, activationHash, expiresAt }) {
      const id = seq++;
      const registrationRef = `REG-${id}`;
      customers.set(id, {
        id,
        contactName,
        phone,
        email,
        companyName,
        tallySerialNumber,
        location,
        status: 'PENDING',
        desktopEnabled: true,
        hasActiveLicence: true
      });
      activations.set(tallySerialNumber, {
        customerId: id,
        serialNumber: tallySerialNumber,
        activationHash,
        expiresAt,
        consumed: false
      });
      return { customerId: id, registrationRef };
    },
    async consumeActivationKey({ serialNumber, activationHash }) {
      const act = activations.get(serialNumber);
      if (!act) return { ok: false, status: 404, error: 'SERIAL_NOT_FOUND' };
      const cust = customers.get(act.customerId);
      if (!cust) return { ok: false, status: 404, error: 'CUSTOMER_NOT_FOUND' };
      if (cust.status === 'SUSPENDED') return { ok: false, status: 403, error: 'CUSTOMER_SUSPENDED' };
      if (cust.status !== 'APPROVED') return { ok: false, status: 403, error: 'CUSTOMER_NOT_APPROVED' };
      if (!cust.desktopEnabled) return { ok: false, status: 403, error: 'DESKTOP_ACCESS_DISABLED' };
      if (act.consumed) return { ok: false, status: 409, error: 'ACTIVATION_KEY_ALREADY_USED' };
      if (new Date() > new Date(act.expiresAt)) return { ok: false, status: 410, error: 'ACTIVATION_KEY_EXPIRED' };
      if (act.activationHash !== activationHash) return { ok: false, status: 401, error: 'INVALID_ACTIVATION_KEY' };
      act.consumed = true;
      return { ok: true, customer: cust };
    },
    async savePasswordSetupToken({ customerId, tokenHash, expiresAt }) {
      setupTokens.set(tokenHash, { customerId, expiresAt, used: false });
    },
    async consumePasswordSetupToken({ tokenHash, passwordHash }) {
      const rec = setupTokens.get(tokenHash);
      if (!rec || rec.used) return { ok: false, status: 400, error: 'INVALID_OR_USED_TOKEN' };
      if (new Date() > new Date(rec.expiresAt)) return { ok: false, status: 410, error: 'TOKEN_EXPIRED' };
      rec.used = true;
      const cust = customers.get(rec.customerId);
      users.set(cust.email, {
        id: rec.customerId,
        customerId: rec.customerId,
        email: cust.email,
        passwordHash,
        failedAttempts: 0,
        lockedUntil: null
      });
      return { ok: true, status: 200 };
    },
    async findConnectorUser(email) {
      const u = users.get(email);
      if (!u) return null;
      const cust = customers.get(u.customerId);
      return {
        ...u,
        companyName: cust.companyName,
        customerStatus: cust.status,
        desktopEnabled: cust.desktopEnabled,
        hasActiveLicence: cust.hasActiveLicence
      };
    },
    async recordFailedLogin(userId) {
      const u = [...users.values()].find((x) => x.id === userId);
      if (!u) return;
      u.failedAttempts += 1;
      if (u.failedAttempts >= 5) {
        u.lockedUntil = new Date(Date.now() + 15 * 60 * 1000);
      }
    },
    async resetFailedLogin(userId) {
      const u = [...users.values()].find((x) => x.id === userId);
      if (!u) return;
      u.failedAttempts = 0;
      u.lockedUntil = null;
    },
    async createActiveSession({ customerId, tokenHash }) {
      sessions.push({ customerId, tokenHash, status: 'ACTIVE' });
    },
    async refreshActivationKey({ email, activationHash, expiresAt }) {
      const cust = [...customers.values()].find((c) => c.email === email);
      if (!cust) return null;
      const act = activations.get(cust.tallySerialNumber);
      if (!act || act.consumed) return null;
      act.activationHash = activationHash;
      act.expiresAt = expiresAt;
      return { serialNumber: cust.tallySerialNumber, contactName: cust.contactName, companyName: cust.companyName };
    }
  };
}

test('Phase 10.4: Complete Registration, Serial Unlock, Password Setup & Login Workflow', async () => {
  const store = createInMemoryOnboardingStore();
  const sentEmails = [];
  const svc = new OnboardingService({
    store,
    sendEmail: async (msg) => sentEmails.push(msg),
    issueJwt: (payload) => `jwt.${Buffer.from(JSON.stringify(payload)).toString('base64url')}`
  });

  // 1. Register customer with 5 fields -> PENDING + auto-generated FSS-SN-* + Welcome Email
  const reg = await svc.registerCustomer({
    contactName: 'Ramesh Kumar',
    phone: '+91-9876543210',
    email: 'ramesh@example.com',
    companyName: 'Kumar Traders',
    location: 'Hyderabad'
  });
  assert.equal(reg.ok, true);
  assert.equal(reg.statusLabel, 'PENDING');
  assert.equal(reg.emailStatus, 'ACCEPTED_BY_SMTP');
  assert.equal(sentEmails.length, 1);
  assert.match(sentEmails[0].text, /FSS Serial Number: FSS-SN-[A-F0-9]{8}/);
  assert.match(sentEmails[0].text, /Activation Key: ACT-/);

  const serialMatch = sentEmails[0].text.match(/FSS Serial Number: (FSS-SN-[A-F0-9]+)/);
  assert.ok(serialMatch);
  const generatedSerial = serialMatch[1];

  // Duplicate email rejected
  const dupEmail = await svc.registerCustomer({
    contactName: 'Other',
    phone: '+91-9876543211',
    email: 'ramesh@example.com',
    companyName: 'Other Co',
    location: 'Delhi'
  });
  assert.equal(dupEmail.error, 'DUPLICATE_EMAIL');

  // SMTP failure is reported accurately as EMAIL_FAILED without discarding customer
  const failingSmtpSvc = new OnboardingService({
    store,
    sendEmail: async () => { throw new Error('SMTP_CONN_REFUSED'); },
    issueJwt: (payload) => `jwt.${Buffer.from(JSON.stringify(payload)).toString('base64url')}`
  });
  const regFailEmail = await failingSmtpSvc.registerCustomer({
    contactName: 'Sita Devi',
    phone: '+91-9876543212',
    email: 'sita@example.com',
    companyName: 'Sita Enterprises',
    location: 'Pune'
  });
  assert.equal(regFailEmail.ok, true);
  assert.equal(regFailEmail.emailStatus, 'EMAIL_FAILED');

  // Resend Welcome Email does not create duplicate customer
  const resendRes = await svc.resendWelcomeEmail({ email: 'sita@example.com' });
  assert.equal(resendRes.ok, true);
  assert.equal(resendRes.emailStatus, 'ACCEPTED_BY_SMTP');
  assert.equal(store.customers.size, 2);

  // Extract activation key from Email 1
  const actKeyMatch = sentEmails[0].text.match(/Activation Key: (ACT-[A-F0-9]+)/);
  assert.ok(actKeyMatch);
  const activationKey = actKeyMatch[1];

  // Unapproved customer rejected on verify
  const unapproved = await svc.verifySerialAndUnlock({ serialNumber: generatedSerial, activationKey });
  assert.equal(unapproved.error, 'CUSTOMER_NOT_APPROVED');

  // Admin approves customer
  store.customers.get(reg.customerId).status = 'APPROVED';

  // Invalid key rejected
  const badKey = await svc.verifySerialAndUnlock({ serialNumber: generatedSerial, activationKey: 'ACT-WRONG' });
  assert.equal(badKey.error, 'INVALID_ACTIVATION_KEY');

  // Valid key succeeds -> Second Email with HTTPS password setup link
  const unlocked = await svc.verifySerialAndUnlock({ serialNumber: generatedSerial, activationKey });
  assert.equal(unlocked.ok, true);
  assert.equal(sentEmails.length, 3);
  assert.match(sentEmails[2].text, /https:\/\/tally\.friendssoftwaresolutions\.in\/setup-password\?token=/);

  // Replay of activation key rejected
  const replay = await svc.verifySerialAndUnlock({ serialNumber: generatedSerial, activationKey });
  assert.equal(replay.error, 'ACTIVATION_KEY_ALREADY_USED');

  // Password setup
  const tokenMatch = sentEmails[2].text.match(/token=([a-f0-9]+)/);
  assert.ok(tokenMatch);
  const setupRes = await svc.setupPassword({ token: tokenMatch[1], password: 'StrongPassword!123' });
  assert.equal(setupRes.ok, true);

  // Token replay rejected
  const setupReplay = await svc.setupPassword({ token: tokenMatch[1], password: 'AnotherPassword!123' });
  assert.equal(setupReplay.ok, false);

  // Password stored as scrypt hash
  const user = store.users.get('ramesh@example.com');
  assert.ok(user.passwordHash.startsWith('scrypt$'));
  assert.equal(verifyPassword('StrongPassword!123', user.passwordHash), true);

  // Login succeeds & issues tenant-scoped JWT + active session
  const login = await svc.loginConnector({ connectorId: 'ramesh@example.com', password: 'StrongPassword!123' });
  assert.equal(login.ok, true);
  assert.ok(login.token);
  assert.equal(store.sessions.length, 1);

  // Suspended customer rejected
  store.customers.get(reg.customerId).status = 'SUSPENDED';
  const suspendedLogin = await svc.loginConnector({ connectorId: 'ramesh@example.com', password: 'StrongPassword!123' });
  assert.equal(suspendedLogin.error, 'CUSTOMER_SUSPENDED');

  // Rate-limiting / lockout after 5 failed attempts
  store.customers.get(reg.customerId).status = 'APPROVED';
  for (let i = 0; i < 5; i++) {
    await svc.loginConnector({ connectorId: 'ramesh@example.com', password: 'WrongPassword' });
  }
  const locked = await svc.loginConnector({ connectorId: 'ramesh@example.com', password: 'StrongPassword!123' });
  assert.equal(locked.error, 'ACCOUNT_LOCKED');
});
