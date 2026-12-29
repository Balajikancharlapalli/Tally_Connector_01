# FSS Tally Connector — Phase 10.4 End-to-End Onboarding Audit & Verification Report

**Project:** FSS Universal Connector Platform  
**Version:** 1.0.0-PROD  
**Scope:** Phase 10.4 Verification (No Phase 11, No Production Deployment)  
**Date:** 2026-12-05

## 1. Verified by Actual Integration Execution

- **Local API (`http://127.0.0.1:4001`)**:
  - `POST /v1/onboarding/register` (`{}`) → **HTTP 400** (`MISSING_REQUIRED_FIELDS`)
  - `POST /v1/onboarding/verify-serial` (`{}`) → **HTTP 400** (`MISSING_SERIAL_OR_KEY`)
  - `POST /v1/onboarding/setup-password` (`{}`) → **HTTP 400** (`INVALID_TOKEN_OR_WEAK_PASSWORD`)
  - `POST /v1/onboarding/login` (`{}`) → **HTTP 400** (`MISSING_CREDENTIALS`)
  - `ONBOARDING_SERVICE_UNAVAILABLE` (`503`) is resolved.
- **Live MySQL 8.4.13 (`127.0.0.1:33061`)** (from Phase 10.3): **4/4 PASS** (`0` failures, `0` skipped) for `MySqlActivationRepository` persistence, concurrency, and `active_sessions`.

## 2. Verified by Automated Unit Tests Only (`14/14 PASS`)

Command:
```powershell
cd C:\Users\Balu\.gemini\antigravity\scratch\FSS-Tally-Connector\src\Cloud\FSS.Connector.API
node --test tests/phase10.4.onboarding.test.js tests/phase10.3.activation.test.js tests/adminCsp.test.js tests/customerDb.test.js tests/phase10.licensing.test.js tests/health.test.js tests/smtpOtp.test.js
```
Result: **14/14 PASS** (`0` failed, `0` skipped):
- `phase10.4.onboarding.test.js`: 6-field registration, duplicate email & serial rejection, `PENDING` status, Welcome Email generation, unapproved/invalid/replayed key rejection, Second Email with single-use HTTPS password setup link, `scrypt` password hashing, token replay rejection, login checks (approval, active licence, Desktop access, 5-attempt lockout, active session).
- Regression suite (`phase10.3.activation.test.js`, `adminCsp.test.js`, `customerDb.test.js`, `phase10.licensing.test.js`, `health.test.js`, `smtpOtp.test.js`): all **PASS**.

## 3. Not Verified / Blocked (Environment Constraints)

1. **Live SMTP Email Delivery (Welcome Email & Second Email)**: Not executed in this session (sandbox has no outbound network).
2. **Live MySQL Execution of `004_phase10_4_onboarding_login.sql`**: Not executed from sandbox (`EACCES 127.0.0.1:33061`).
3. **Live Desktop WPF Build & End-to-End UI Click-Through**: `dotnet build` and GUI execution are blocked in the agent sandbox (`MSB5021`).

## 4. Files Changed

- `database/central/004_phase10_4_onboarding_login.sql`
- `src/Cloud/FSS.Connector.API/src/services/onboardingService.js`
- `src/Cloud/FSS.Connector.API/src/services/mysqlOnboardingStore.js`
- `src/Cloud/FSS.Connector.API/src/app.js`
- `src/Cloud/FSS.Connector.API/tests/phase10.4.onboarding.test.js`
- `src/Desktop/FSS.Connector.Desktop/MainWindow.xaml`
- `src/Desktop/FSS.Connector.Desktop/MainWindow.xaml.cs`

## 5. Exact Remaining Acceptance Criteria

1. Apply `database/central/004_phase10_4_onboarding_login.sql` to the local MySQL `fss_connector_platform` database.
2. Build and launch `src/Desktop/FSS.Connector.Desktop/FSS.Connector.Desktop.csproj` in local Windows PowerShell.
3. Complete one real end-to-end customer registration (`Register` → Welcome Email → Admin Approval → `Verify Serial` → Second Email → `Set Password` → `Login` → `MainConnectorView` with `Dashboard`, `Logs`, `Settings`, `Account`).
