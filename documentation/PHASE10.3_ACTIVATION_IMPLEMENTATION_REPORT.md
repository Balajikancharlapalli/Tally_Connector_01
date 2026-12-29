# Phase 10.3 – Customer Email Activation Implementation Report

**Date:** 2026-12-05  
**Version:** 1.0.0-PROD  

## 1. 5-Stage Customer Email Activation (`src/Cloud/FSS.Connector.API/src/services/activationService.js`)
- `POST /v1/activation/request`: Validates email, checks customer approval/suspension/Desktop access, generates `FSS-SN-XXXXXXXX` + SHA-256 hashed `ActivationKey`, and sends Email 1 (`FSS Tally Connector — Activation Details`).
- `POST /v1/activation/verify-key`: Validates `serialNumber` + `activationKey` hash (single-use, 15m expiry), generates SHA-256 hashed `UnlockKey`, and sends Email 2 (`FSS Tally Connector — Unlock Key`) with `ConnectorId` (`email`).
- `POST /v1/activation/unlock`: Validates `connectorId` + `unlockKey` hash, consumes unlock key atomically, activates `DESKTOP` session, and issues `CUSTOMER_ADMIN` JWT.
- **Tests (`tests/phase10.3.activation.test.js`):** **PASS** (included in `13/13` unit suite).
