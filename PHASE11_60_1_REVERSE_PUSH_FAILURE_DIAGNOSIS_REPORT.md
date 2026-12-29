# Phase 11.60.1 — Diagnose `PushMastersAsync` Failure Report

## Classification: `REQUEST_SCHEMA_MISMATCH` / `PHP_VALIDATION_FAILURE`

## 1. Exact HTTP Response
- **Endpoint**: `POST http://127.0.0.1:4200/v1/sync/push/masters`
- **HTTP Status**: `400`
- **Response Body**: `{"error": "VALIDATION_ERROR"}`

---

## 2. Root Cause (`src/Cloud/FSS.CustomerData.PHP/index.php`, lines 55–58)
```php
if ($method === 'POST' && $path === '/v1/sync/push/masters') {
    $companyName = $body['companyName'] ?? '';
    $ledgers = $body['bundle']['ledgers'] ?? ($body['ledgers'] ?? []);
    if ($companyName === '') json_out(400, ['error' => 'VALIDATION_ERROR']);
```
- The PHP endpoint requires **`companyName`** (non-empty string) in the JSON request body.
- In Phase 11.60, the test payload sent `companyId = 1` without `companyName`, causing PHP to return `HTTP 400` (`VALIDATION_ERROR`), which `CustomerDataApiClient.PushMastersAsync` surfaced as `False`.

---

## 3. Hostinger Database State (`u588459601_tally`)
- `FSS_TALLY_TO_WEB_20261217_P1` remains absent from `ledgers` (`[]`).
- `export_queue` `#1` (`ledger-5`) and `#2` (`voucher-3`) remain `PENDING` and unchanged.

---

## 4. Recommended Minimal Fix
Include `"companyName": "Balaji Softwaren Limited"` (and optionally `"companyGuid": "Balaji Softwaren Limited"`) in the `PushMastersAsync` payload when calling `POST /v1/sync/push/masters`.
