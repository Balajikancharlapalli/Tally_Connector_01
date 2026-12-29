import test from 'node:test';
import assert from 'node:assert/strict';
import { createLicensingStore } from '../src/services/licensingService.js';
import { createActivationStore } from '../src/services/activationService.js';

test('Phase 10.3: 5-stage customer email activation, replay protection, and revocation', () => {
  const licensing = createLicensingStore();
  const activation = createActivationStore(licensing);

  const { customer } = licensing.registerCustomer('buyer@company.com', 'Buyer Co');
  assert.equal(activation.requestActivation('buyer@company.com').error, 'CUSTOMER_NOT_APPROVED');

  licensing.approveCustomer(customer.id, 1);

  // Stage 1-2: Request activation -> SerialNumber + ActivationKey
  const reqRes = activation.requestActivation('buyer@company.com');
  assert.equal(reqRes.ok, true);
  assert.match(reqRes.serialNumber, /^FSS-SN-[A-Z0-9]{8}$/);

  // Stage 3-4: Verify ActivationKey -> UnlockKey
  assert.equal(activation.verifyActivationKey(reqRes.serialNumber, 'WRONG').error, 'INVALID_ACTIVATION_KEY');
  const verRes = activation.verifyActivationKey(reqRes.serialNumber, reqRes.activationKey);
  assert.equal(verRes.ok, true);
  assert.equal(verRes.connectorId, 'buyer@company.com');

  // Replay of ActivationKey fails
  assert.equal(activation.verifyActivationKey(reqRes.serialNumber, reqRes.activationKey).error, 'ACTIVATION_KEY_ALREADY_USED');

  // Stage 5: Unlock -> Desktop session + CUSTOMER_ADMIN
  assert.equal(activation.completeUnlock('other@company.com', verRes.unlockKey).error, 'UNLOCK_NOT_FOUND');
  assert.equal(activation.completeUnlock('buyer@company.com', 'WRONG').error, 'INVALID_UNLOCK_KEY');
  const unlockRes = activation.completeUnlock('buyer@company.com', verRes.unlockKey, 'WIN-PC-1');
  assert.equal(unlockRes.ok, true);
  assert.equal(unlockRes.customerId, customer.id);

  // Replay of UnlockKey fails
  assert.equal(activation.completeUnlock('buyer@company.com', verRes.unlockKey).error, 'UNLOCK_NOT_FOUND');
});
