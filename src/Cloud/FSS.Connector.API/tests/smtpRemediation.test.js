import test from 'node:test';
import assert from 'node:assert/strict';
import { sendActivationEmail, verifySmtpConnection, resetSmtpTransportCache } from '../src/services/emailOtpService.js';
import { OnboardingService } from '../src/services/onboardingService.js';

test('SMTP: verifySmtpConnection classifies auth failure safely', async () => {
  const err = new Error('Invalid login: 535-5.7.8 Username and Password not accepted');
  err.code = 'EAUTH';
  err.responseCode = 535;
  const res = await verifySmtpConnection({ verify: async () => { throw err; } });
  assert.equal(res.ok, false);
  assert.equal(res.status, 502);
  assert.equal(res.error, 'SMTP_AUTH_FAILED');
});

test('SMTP: sendActivationEmail classifies TLS failure safely', async () => {
  const err = new Error('TLS handshake failed');
  err.code = 'ESOCKET';
  const res = await sendActivationEmail('user@example.com', 'Subj', 'Body', {
    sendMail: async () => { throw err; }
  });
  assert.equal(res.ok, false);
  assert.equal(res.sent, false);
  assert.equal(res.error, 'SMTP_TLS_ERROR');
});

test('SMTP: sendActivationEmail rejects when recipient is rejected', async () => {
  const res = await sendActivationEmail('bad@example.com', 'Subj', 'Body', {
    sendMail: async () => ({ messageId: '1', accepted: [], rejected: ['bad@example.com'] })
  });
  assert.equal(res.ok, false);
  assert.equal(res.sent, false);
  assert.equal(res.error, 'SMTP_RECIPIENT_REJECTED');
});

test('Onboarding: resendWelcomeEmail preserves existing activation hash when SMTP fails', async () => {
  let refreshCalled = false;
  const store = {
    findPendingActivationByEmail: async () => ({
      act_id: 1, serialNumber: 'FSS-SN-1234', contactName: 'Test', companyName: 'TestCo'
    }),
    refreshActivationKey: async () => { refreshCalled = true; return { act_id: 1 }; }
  };
  const svc = new OnboardingService({
    store,
    sendEmail: async () => ({ ok: false, sent: false, error: 'SMTP_DELIVERY_FAILED' })
  });
  const res = await svc.resendWelcomeEmail({ email: 'user@example.com' });
  assert.equal(res.ok, false);
  assert.equal(res.status, 502);
  assert.equal(refreshCalled, false);
});

test('Onboarding: resendWelcomeEmail activates replacement key only after SMTP acceptance', async () => {
  let refreshedHash = null;
  const store = {
    findPendingActivationByEmail: async () => ({
      act_id: 1, serialNumber: 'FSS-SN-1234', contactName: 'Test', companyName: 'TestCo'
    }),
    refreshActivationKey: async ({ activationHash }) => { refreshedHash = activationHash; return { act_id: 1 }; }
  };
  const svc = new OnboardingService({
    store,
    sendEmail: async () => ({ ok: true, sent: true, accepted: ['user@example.com'], rejected: [] })
  });
  const res = await svc.resendWelcomeEmail({ email: 'user@example.com' });
  assert.equal(res.ok, true);
  assert.equal(res.status, 200);
  assert.equal(res.emailStatus, 'ACCEPTED_BY_SMTP');
  assert.ok(refreshedHash && refreshedHash.length === 64);
});

test('Onboarding: concurrent resendWelcomeEmail requests are prevented', async () => {
  const store = {
    findPendingActivationByEmail: async () => {
      await new Promise((r) => setTimeout(r, 40));
      return { act_id: 1, serialNumber: 'FSS-SN-1234', contactName: 'Test', companyName: 'TestCo' };
    },
    refreshActivationKey: async () => ({ act_id: 1 })
  };
  const svc = new OnboardingService({
    store,
    sendEmail: async () => ({ ok: true, sent: true, accepted: ['user@example.com'], rejected: [] })
  });
  const [r1, r2] = await Promise.all([
    svc.resendWelcomeEmail({ email: 'user@example.com' }),
    svc.resendWelcomeEmail({ email: 'user@example.com' })
  ]);
  const statuses = [r1.status, r2.status].sort();
  assert.deepEqual(statuses, [200, 409]);
});

test('Onboarding: resendWelcomeEmail handles DB failure after SMTP acceptance', async () => {
  const store = {
    findPendingActivationByEmail: async () => ({
      act_id: 1, serialNumber: 'FSS-SN-1234', contactName: 'Test', companyName: 'TestCo'
    }),
    refreshActivationKey: async () => { throw new Error('DB_DOWN'); }
  };
  const svc = new OnboardingService({
    store,
    sendEmail: async () => ({ ok: true, sent: true, accepted: ['user@example.com'], rejected: [] })
  });
  const res = await svc.resendWelcomeEmail({ email: 'user@example.com' });
  assert.equal(res.ok, false);
  assert.equal(res.status, 500);
  assert.equal(res.error, 'ACTIVATION_PERSISTENCE_FAILED');
  resetSmtpTransportCache();
});
