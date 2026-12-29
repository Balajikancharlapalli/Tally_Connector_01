# Build Verification Report — v1.0.0 (Platform API URL Fix)

- **Cloud API (`npm.cmd test`):** 31 passed, 0 failed, 0 skipped.
- **MySQL 8.4 Integration (`npm run test:mysql` on disposable container):** 5 passed, 0 failed, 0 skipped.
- **.NET Solution (`dotnet build FSS-Tally-Connector.sln -c Release`):** 0 Warning(s), 0 Error(s).
- **.NET Unit Tests (`dotnet test FSS-Tally-Connector.sln -c Release`):** 60 passed, 0 failed, 10 skipped (`Live_Phase*` requiring live Tally).
- **Desktop Publish (`win-x64` self-contained):** Succeeded (`FSS.Connector.Desktop.exe`, 162,304 bytes, SHA-256: `EB5E99E10AC6F29C8FAEE6AE4DCC13B90D1F2492C03F7349906F590C91376FFE`).
- **Inno Setup 6.7.3 (`ISCC.exe`):** Succeeded (`FSS-Tally-Connector-Setup.exe`, 46,662,595 bytes, SHA-256: `B68B9E4327006750FAB0EC515D410BF35D97A8701BD29BFF2492362A313BCFAE`).
