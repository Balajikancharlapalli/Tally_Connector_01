# Phase 10.3 – MySQL Persistence Verification Report

**Date:** 2026-12-05  
**Version:** 1.0.0-PROD  

## 1. Persistence & Concurrency Hardening
- **`mysqlActivationRepository.js`:** Both `verifyActivationKey` and `completeUnlock` use `SELECT ... FOR UPDATE` and check `updRes.affectedRows === 1` on conditional `UPDATE` inside MySQL transactions, rolling back if `affectedRows !== 1` or if `active_sessions` insert fails.
- **Migration (`database/central/003_phase10_3_activations.sql`):** Forward-only `CREATE TABLE IF NOT EXISTS customer_activations` with `UNIQUE KEY uk_ca_serial` and `FK` to `customers(id)`.

## 2. Remaining In-Memory Dependencies
- When `USE_MYSQL_PERSISTENCE` is not `'true'`, `app.js` uses `createLicensingStore()` (in-memory).
- Live disposable MySQL 8.4 restart & concurrency test for `003_phase10_3_activations.sql` is **NOT EXECUTED** in this sandbox.

**Phase 11 has not started.**
