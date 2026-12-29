# FSS Tally Connector – Database Design

## 1. Central Platform Database (`fss_connector_platform`)
Defined in `database/central/001_central_schema.sql`:
- `customers`
- `users`
- `licences`
- `devices`
- `customer_databases`
- `company_registry`
- `api_credentials`
- `audit_logs`

## 2. Customer Isolated Database (`fss_customer_{customer_id}`)
Defined in `database/customer/001_customer_schema.sql`:
- `tally_companies`, `groups`, `ledgers`, `stock_groups`, `units`, `stock_items`, `godowns`, `cost_centres`, `voucher_types`
- `vouchers`, `voucher_entries`, `inventory_entries` (uniqueness enforced via `(company_id, tally_guid)`, never voucher number alone)
- `sync_jobs`, `sync_records`, `sync_conflicts`, `import_queue`, `export_queue`, `error_logs`

## 3. Migrations
Run `node database/migrations/migrate.js` with `DB_HOST`, `DB_PORT`, `DB_USER`, `DB_PASSWORD` configured in `.env`.
