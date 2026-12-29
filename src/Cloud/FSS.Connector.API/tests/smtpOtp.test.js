import test from 'node:test';
import assert from 'node:assert/strict';
import { isSmtpConfigured, sendOtpEmail } from '../src/services/emailOtpService.js';

test('Email OTP: rejects invalid email and fails safely when SMTP is not configured', async () => {
  const prevHost = process.env.SMTP_HOST;
  delete process.env.SMTP_HOST;
  try {
    assert.equal(isSmtpConfigured(), false);
    const badEmail = await sendOtpEmail('not-an-email', '123456');
    assert.equal(badEmail.ok, false);
    assert.equal(badEmail.error, 'INVALID_EMAIL');

    const unconfigured = await sendOtpEmail('user@example.com', '123456');
    assert.equal(unconfigured.ok, false);
    assert.equal(unconfigured.error, 'SMTP_NOT_CONFIGURED');
  } finally {
    if (prevHost !== undefined) process.env.SMTP_HOST = prevHost;
  }
});

test('Email OTP: sends via transport and handles SMTP rejection safely', async () => {
  let sentTo = null;
  const mockTransport = {
    sendMail: async (msg) => { sentTo = msg.to; }
  };
  const okRes = await sendOtpEmail('user@example.com', '654321', mockTransport);
  assert.equal(okRes.ok, true);
  assert.equal(sentTo, 'user@example.com');

  const failTransport = {
    sendMail: async () => { throw new Error('550 Relay denied'); }
  };
  const failRes = await sendOtpEmail('user@example.com', '654321', failTransport);
  assert.equal(failRes.ok, false);
  assert.equal(failRes.error, 'SMTP_DELIVERY_FAILED');
});
