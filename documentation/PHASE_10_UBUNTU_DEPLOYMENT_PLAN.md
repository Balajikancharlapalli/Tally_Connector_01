# Phase 10 – Ubuntu Server Deployment Plan (`fss-server`)

**Target:** `fss-server` (`/srv/fss-server/tally-connector/`)  
**Service:** `fss-tally-api` (port `4000` bound to `${NETBIRD_IP:-127.0.0.1}:4000:4000`, never `0.0.0.0`)  

## 1. Network & Preflight Inspection (No Changes)
```bash
ssh fss-server "ip addr show wt0 || netbird status"
ssh fss-server "sudo ufw status"
ssh fss-server "mysql -e 'SHOW DATABASES;'"
```

## 2. Environment Variables (`.env` on Server, Never Committed)
Confirmed from `getCentralPool()` (`src/db/pool.js`) and `auth.js`:
- `NODE_ENV=production`, `PORT=4000`, `NETBIRD_IP=<server-netbird-ip>`
- `DB_HOST`, `DB_PORT=3306`, `DB_NAME=fss_connector_platform`, `DB_USER`, `DB_PASSWORD`
- `JWT_SECRET=<strong-random-secret>`

## 3. Timestamped Backup (Outside Deployment Directory)
```bash
sudo mkdir -p /var/backups/fss-tally
BACKUP_FILE="/var/backups/fss-tally/fss_connector_platform_$(date +%Y%m%d_%H%M%S).sql"
mysqldump -u root -p fss_connector_platform > "$BACKUP_FILE"
test -s "$BACKUP_FILE" && echo "Backup verified non-empty: $BACKUP_FILE"
```

## 4. Database Migrations (Requires Explicit Approval)
```bash
mysql -u root -p fss_connector_platform < database/central/001_central_schema.sql
mysql -u root -p fss_connector_platform < database/central/002_phase10_licensing_sessions.sql
```

## 5. Separate Rollback Procedures
- **Application Rollback:** `cd /srv/fss-server/tally-connector && docker compose down` (does not alter database).
- **Database Rollback:** Requires explicit approval and documented restore from `"$BACKUP_FILE"` (never auto-restored over live data).
