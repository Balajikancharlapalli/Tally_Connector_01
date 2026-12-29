# Phase 11.47.1 — TallyPrime XML Endpoint Responsiveness Diagnosis Report

## 1. Tally Process & Port 9000 Status
- **Process**: `tally` (PID `9628`), `Responding=True`, **`MainWindowTitle="Error"`**.
- **Single Instance**: Only one `tally` process is running (alongside `tallygatewayserver` PID `5544` and `tallyscheduler` PID `14648`).
- **Port 9000 Ownership**:
  - `0.0.0.0:9000` (`Listen`) -> PID `9628` (`tally`).
  - `[::]:9000` (`Listen`) -> PID `9628` (`tally`).

---

## 2. TCP, HTTP & Minimal XML Test Results (`http://127.0.0.1:9000`)
- **TCP Connectivity (`Test-NetConnection 127.0.0.1 -Port 9000`)**: `TcpTestSucceeded=True`.
- **HTTP GET (5s timeout)**: `ERROR MS=5065` — `The request was canceled due to the configured HttpClient.Timeout of 5 seconds elapsing.`
- **Minimal Valid `Export` XML (`List of Companies`, 5s timeout)**: `ERROR MS=5013` — `The request was canceled due to the configured HttpClient.Timeout of 5 seconds elapsing.`

---

## 3. Root Cause
TallyPrime (`tally.exe`, PID `9628`) is listening on port `9000` and accepting TCP connections, **but its `MainWindowTitle` is `Error`**. TallyPrime is currently blocked on a modal **Error** dialog in the UI, which stalls its XML/HTTP request handler and causes all incoming XML requests to hang until timeout.

---

## 4. Recommended Manual Recovery Steps
1. Switch to the **TallyPrime** window on Windows 11.
2. Read and dismiss the modal **Error** dialog (or press `Esc` / `Enter` as appropriate).
3. Confirm **Balaji Softwaren Limited** is open on the Gateway of Tally screen.
4. Re-run Phase 11.47 Stage 2 dependency verification (`List of Companies`, `Sundry Debtors`, `FSS_P5_LEDGER_20261214135615`, `P11_45_LEDGER_1797421603`) before any Tally import.
