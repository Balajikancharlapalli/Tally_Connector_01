# FSS Tally Connector – Architecture (v1.0.0-PROD)

## 1. High-Level Data Flows
- **Tally → Database:** TallyPrime / Tally ERP 9 → FSS Desktop Connector / Worker Service → Cloud API (`/v1`) → Customer Isolated Database (`fss_customer_{customer_id}`).
- **Database → Tally:** Customer Database → Cloud API (`/v1`) → FSS Desktop Connector / Worker Service → TallyPrime / Tally ERP 9.

## 2. Modular Solution Structure
- `src/Core/FSS.Connector.Core`: Domain models, enums, `ITallyAdapter`, and `ErrorCodes`.
- `src/Tally/FSS.Tally.XML`: XXE-safe HTTP/XML client and response parser.
- `src/Tally/FSS.Tally.TDL`: TDL collection and report request builders.
- `src/Tally/FSS.Tally.Prime`: Independent TallyPrime adapter.
- `src/Tally/FSS.Tally.ERP9`: Independent Tally ERP 9 adapter.
- `src/Tally/FSS.Tally.Discovery`: Port scanning and version detection.
- `src/Synchronization/FSS.Sync.Engine`: Bidirectional sync orchestrator, persistent queues, duplicate prevention.
- `src/Infrastructure/*`: API client, MySQL/MariaDB database access, Windows DPAPI security, Serilog logging.
- `src/Desktop/FSS.Connector.Desktop`: C# WPF enterprise dashboard.
- `src/Services/FSS.Connector.Service`: .NET 10 Windows Worker Service.
- `src/Cloud/FSS.Connector.API`: Node.js + Express + WebSocket + Swagger Cloud API.
