import test from 'node:test';
import assert from 'node:assert/strict';
import { createLicensingStore, generateLicenceKey } from '../src/services/licensingService.js';

test('Phase 10: Licence format FSS-XXXX-XXXX-XXXX-XXXX and OTP + Approval + Session rules', () => {
  const key = generateLicenceKey();
  assert.match(key, /^FSS-[A-Z0-9]{4}-[A-Z0-9]{4}-[A-Z0-9]{4}-[A-Z0-9]{4}$/);

  const store = createLicensingStore();
  const { customer, otp } = store.registerCustomer('owner@acme.com', 'Acme Pvt Ltd');
  assert.equal(customer.status, 'PENDING');

  // Cannot issue licence before approval
  assert.equal(store.issueLicence(customer.id, 1).ok, false);

  // OTP verification
  assert.equal(store.verifyOtp('owner@acme.com', '000000').error, 'OTP_INVALID');
  assert.equal(store.verifyOtp('owner@acme.com', otp).ok, true);

  // Admin approval & licence issuance
  store.approveCustomer(customer.id, 1);
  const issued = store.issueLicence(customer.id, 1);
  assert.equal(issued.ok, true);
  assert.match(issued.licenceKey, /^FSS-[A-Z0-9]{4}-[A-Z0-9]{4}-[A-Z0-9]{4}-[A-Z0-9]{4}$/);

  // Desktop enabled, Mobile disabled -> 403 PRODUCT_DISABLED
  assert.equal(store.activateSession(customer.id, 'DESKTOP', 'dev-d1').status, 200);
  assert.equal(store.activateSession(customer.id, 'MOBILE', 'dev-m1').error, 'PRODUCT_DISABLED');

  // Enable Mobile -> coexistence allowed
  store.setProductAccess(customer.id, true, true, 1);
  assert.equal(store.activateSession(customer.id, 'MOBILE', 'dev-m1').status, 200);

  // Second Desktop session -> 409 conflict, then transferConfirmed=true succeeds
  assert.equal(store.activateSession(customer.id, 'DESKTOP', 'dev-d2').status, 409);
  assert.equal(store.activateSession(customer.id, 'DESKTOP', 'dev-d2', true).status, 200);

  // Suspension invalidates all sessions
  store.suspendCustomer(customer.id, 1);
  assert.equal(store.activateSession(customer.id, 'DESKTOP', 'dev-d2').status, 403);
  assert.ok(store.getAuditLogs().length >= 5);
});
