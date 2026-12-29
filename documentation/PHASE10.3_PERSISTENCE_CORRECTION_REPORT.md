# Phase 10.3 – Persistence Correction Report

**Date:** 2026-12-05  
**Version:** 1.0.0-PROD  

## 1. Files Created
- `database/central/003_phase10_3_activations.sql`: Forward-only migration adding `customer_activations` (`serial_number`, `activation_hash`, `unlock_hash`, `stage`, `status`, `expires_at`, `verified_at`, `unlocked_at`).
- `src/Cloud/FSS.Connector.API/src/services/mysqlActivationRepository.js`: `MySqlActivationRepository` using `getCentralPool()`, `SELECT ... FOR UPDATE`, and conditional `UPDATE` inside MySQL transactions so activation and unlock keys are single-use and survive API restarts.

## 2. Status
- **No production deployment or production migrations executed.**
- **Phase 11 has not started.**
