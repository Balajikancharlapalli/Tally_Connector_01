# Phase 10.3 – Customer Persistence & MySQL 8.4 Test Report

**Date:** 2026-12-05  
**Version:** 1.0.0-PROD  

## 1. Execution Status
- **Live MySQL 8.4 Integration:** **NOT EXECUTED** in this sandbox (no Docker/MySQL daemon accessible inside the sandbox).
- **Unit Suite (`13/13 PASS`):** Verified in-process (`phase10.3.activation.test.js`, `adminCsp.test.js`, `customerDb.test.js`, `phase10.licensing.test.js`, `health.test.js`, `smtpOtp.test.js`).

## 2. Reproducible Disposable MySQL 8.4 Verification Commands (Windows PowerShell)
```powershell
$pw = "TestOnly_StrongPassword_2026"
docker run -d --name fss-tally-phase10-3-mysql -e MYSQL_ROOT_PASSWORD=$pw -p 127.0.0.1:33061:3306 mysql:8.4
do { Start-Sleep -Seconds 2; docker exec fss-tally-phase10-3-mysql mysqladmin ping -h 127.0.0.1 -u root -p$pw --silent } until ($LASTEXITCODE -eq 0)

Get-Content database\central\001_central_schema.sql | docker exec -i fss-tally-phase10-3-mysql mysql -u root -p$pw
Get-Content database\central\002_phase10_licensing_sessions.sql | docker exec -i fss-tally-phase10-3-mysql mysql -u root -p$pw
Get-Content database\central\003_phase10_3_activations.sql | docker exec -i fss-tally-phase10-3-mysql mysql -u root -p$pw

# Cleanup after testing:
docker rm -f fss-tally-phase10-3-mysql
```

**Phase 11 has not started.**
