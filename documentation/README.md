# FSS Tally Connector (v1.0.0-PROD)

**Company:** Friends Software Solutions

## Architecture
- **Desktop App:** `src/Desktop/FSS.Connector.Desktop` (C# WPF, .NET 10)
- **Background Service:** `src/Services/FSS.Connector.Service` (.NET 10 Worker Service)
- **Tally Adapters:** `FSS.Tally.Prime`, `FSS.Tally.ERP9`, `FSS.Tally.XML`, `FSS.Tally.TDL`, `FSS.Tally.Discovery`
- **Sync Engine:** `src/Synchronization/FSS.Sync.Engine`
- **Cloud API & WebSocket:** `src/Cloud/FSS.Connector.API` (Node.js + Express + `ws` + Swagger)
- **Database:** `database/central/001_central_schema.sql` (`fss_connector_platform`) & `database/customer/001_customer_schema.sql` (`fss_customer_{customer_id}`)
- **Installer:** `installer/FSS_Tally_Connector_Setup.iss` -> `FSS_Tally_Connector_Setup.exe`
