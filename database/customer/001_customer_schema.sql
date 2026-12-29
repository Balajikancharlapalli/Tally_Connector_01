-- FSS Tally Connector - Customer Isolated Database Schema Template
-- Database: fss_customer_{customer_id}
-- Engine: MySQL 8.0+ / MariaDB 10.6+

CREATE TABLE IF NOT EXISTS `tally_companies` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `company_guid` VARCHAR(128) NOT NULL,
  `company_name` VARCHAR(255) NOT NULL,
  `formal_name` VARCHAR(255) NULL,
  `tally_version` VARCHAR(32) NOT NULL,
  `books_from` DATE NULL,
  `starting_from` DATE NULL,
  `gstin` VARCHAR(20) NULL,
  `state_name` VARCHAR(100) NULL,
  `country_name` VARCHAR(100) NULL,
  `currency_symbol` VARCHAR(16) NULL,
  `last_alter_id` BIGINT NOT NULL DEFAULT 0,
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  `updated_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_tally_company_guid` (`company_guid`)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `groups` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `company_id` BIGINT UNSIGNED NOT NULL,
  `tally_guid` VARCHAR(128) NOT NULL,
  `name` VARCHAR(255) NOT NULL,
  `parent_name` VARCHAR(255) NULL,
  `is_revenue` TINYINT(1) NOT NULL DEFAULT 0,
  `is_deemed_positive` TINYINT(1) NOT NULL DEFAULT 0,
  `alter_id` BIGINT NOT NULL DEFAULT 0,
  `source_system` VARCHAR(32) NOT NULL DEFAULT 'TALLY',
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  `updated_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_groups_company_guid` (`company_id`, `tally_guid`),
  UNIQUE KEY `uk_groups_company_name` (`company_id`, `name`),
  CONSTRAINT `fk_groups_company` FOREIGN KEY (`company_id`) REFERENCES `tally_companies` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `ledgers` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `company_id` BIGINT UNSIGNED NOT NULL,
  `tally_guid` VARCHAR(128) NOT NULL,
  `name` VARCHAR(255) NOT NULL,
  `alias` VARCHAR(255) NULL,
  `parent_group` VARCHAR(255) NOT NULL,
  `opening_balance` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
  `closing_balance` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
  `gstin` VARCHAR(20) NULL,
  `gst_registration_type` VARCHAR(64) NULL,
  `pan` VARCHAR(20) NULL,
  `state_name` VARCHAR(100) NULL,
  `email` VARCHAR(255) NULL,
  `phone` VARCHAR(64) NULL,
  `alter_id` BIGINT NOT NULL DEFAULT 0,
  `source_system` VARCHAR(32) NOT NULL DEFAULT 'TALLY',
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  `updated_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_ledgers_company_guid` (`company_id`, `tally_guid`),
  UNIQUE KEY `uk_ledgers_company_name` (`company_id`, `name`),
  CONSTRAINT `fk_ledgers_company` FOREIGN KEY (`company_id`) REFERENCES `tally_companies` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `stock_groups` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `company_id` BIGINT UNSIGNED NOT NULL,
  `tally_guid` VARCHAR(128) NOT NULL,
  `name` VARCHAR(255) NOT NULL,
  `parent_name` VARCHAR(255) NULL,
  `alter_id` BIGINT NOT NULL DEFAULT 0,
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  `updated_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_stock_groups_company_guid` (`company_id`, `tally_guid`),
  UNIQUE KEY `uk_stock_groups_company_name` (`company_id`, `name`),
  CONSTRAINT `fk_stock_groups_company` FOREIGN KEY (`company_id`) REFERENCES `tally_companies` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `units` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `company_id` BIGINT UNSIGNED NOT NULL,
  `tally_guid` VARCHAR(128) NOT NULL,
  `symbol` VARCHAR(64) NOT NULL,
  `formal_name` VARCHAR(128) NULL,
  `uqc` VARCHAR(32) NULL,
  `decimal_places` INT NOT NULL DEFAULT 2,
  `alter_id` BIGINT NOT NULL DEFAULT 0,
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  `updated_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_units_company_guid` (`company_id`, `tally_guid`),
  UNIQUE KEY `uk_units_company_symbol` (`company_id`, `symbol`),
  CONSTRAINT `fk_units_company` FOREIGN KEY (`company_id`) REFERENCES `tally_companies` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `stock_items` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `company_id` BIGINT UNSIGNED NOT NULL,
  `tally_guid` VARCHAR(128) NOT NULL,
  `name` VARCHAR(255) NOT NULL,
  `alias` VARCHAR(255) NULL,
  `parent_group` VARCHAR(255) NULL,
  `category` VARCHAR(255) NULL,
  `base_unit` VARCHAR(64) NULL,
  `hsn_code` VARCHAR(32) NULL,
  `gst_rate` DECIMAL(6,2) NULL,
  `opening_balance` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
  `opening_rate` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
  `opening_value` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
  `alter_id` BIGINT NOT NULL DEFAULT 0,
  `source_system` VARCHAR(32) NOT NULL DEFAULT 'TALLY',
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  `updated_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_stock_items_company_guid` (`company_id`, `tally_guid`),
  UNIQUE KEY `uk_stock_items_company_name` (`company_id`, `name`),
  CONSTRAINT `fk_stock_items_company` FOREIGN KEY (`company_id`) REFERENCES `tally_companies` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `godowns` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `company_id` BIGINT UNSIGNED NOT NULL,
  `tally_guid` VARCHAR(128) NOT NULL,
  `name` VARCHAR(255) NOT NULL,
  `parent_name` VARCHAR(255) NULL,
  `alter_id` BIGINT NOT NULL DEFAULT 0,
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  `updated_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_godowns_company_guid` (`company_id`, `tally_guid`),
  CONSTRAINT `fk_godowns_company` FOREIGN KEY (`company_id`) REFERENCES `tally_companies` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `cost_centres` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `company_id` BIGINT UNSIGNED NOT NULL,
  `tally_guid` VARCHAR(128) NOT NULL,
  `name` VARCHAR(255) NOT NULL,
  `category` VARCHAR(255) NULL,
  `parent_name` VARCHAR(255) NULL,
  `alter_id` BIGINT NOT NULL DEFAULT 0,
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  `updated_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_cost_centres_company_guid` (`company_id`, `tally_guid`),
  CONSTRAINT `fk_cost_centres_company` FOREIGN KEY (`company_id`) REFERENCES `tally_companies` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `voucher_types` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `company_id` BIGINT UNSIGNED NOT NULL,
  `tally_guid` VARCHAR(128) NOT NULL,
  `name` VARCHAR(255) NOT NULL,
  `parent_type` VARCHAR(255) NOT NULL,
  `numbering_method` VARCHAR(64) NULL,
  `alter_id` BIGINT NOT NULL DEFAULT 0,
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  `updated_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_voucher_types_company_guid` (`company_id`, `tally_guid`),
  UNIQUE KEY `uk_voucher_types_company_name` (`company_id`, `name`),
  CONSTRAINT `fk_voucher_types_company` FOREIGN KEY (`company_id`) REFERENCES `tally_companies` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `vouchers` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `company_id` BIGINT UNSIGNED NOT NULL,
  `tally_guid` VARCHAR(128) NOT NULL,
  `master_id` BIGINT NULL,
  `alter_id` BIGINT NOT NULL DEFAULT 0,
  `voucher_number` VARCHAR(128) NOT NULL,
  `voucher_type` VARCHAR(128) NOT NULL,
  `voucher_date` DATE NOT NULL,
  `reference_number` VARCHAR(128) NULL,
  `party_ledger_name` VARCHAR(255) NULL,
  `narration` TEXT NULL,
  `total_amount` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
  `is_cancelled` TINYINT(1) NOT NULL DEFAULT 0,
  `is_optional` TINYINT(1) NOT NULL DEFAULT 0,
  `source_system` VARCHAR(32) NOT NULL DEFAULT 'TALLY',
  `source_record_id` VARCHAR(128) NULL,
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  `updated_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_vouchers_company_guid` (`company_id`, `tally_guid`),
  KEY `idx_vouchers_company_date` (`company_id`, `voucher_date`),
  KEY `idx_vouchers_type_num` (`company_id`, `voucher_type`, `voucher_number`),
  CONSTRAINT `fk_vouchers_company` FOREIGN KEY (`company_id`) REFERENCES `tally_companies` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `voucher_entries` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `voucher_id` BIGINT UNSIGNED NOT NULL,
  `ledger_name` VARCHAR(255) NOT NULL,
  `is_deemed_positive` TINYINT(1) NOT NULL DEFAULT 0,
  `amount` DECIMAL(18,4) NOT NULL,
  `cost_centre_name` VARCHAR(255) NULL,
  `bill_allocations_json` JSON NULL,
  PRIMARY KEY (`id`),
  KEY `idx_ve_voucher` (`voucher_id`),
  CONSTRAINT `fk_ve_voucher` FOREIGN KEY (`voucher_id`) REFERENCES `vouchers` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `inventory_entries` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `voucher_id` BIGINT UNSIGNED NOT NULL,
  `stock_item_name` VARCHAR(255) NOT NULL,
  `godown_name` VARCHAR(255) NULL,
  `is_deemed_positive` TINYINT(1) NOT NULL DEFAULT 0,
  `actual_qty` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
  `billed_qty` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
  `rate` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
  `amount` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
  `unit_symbol` VARCHAR(64) NULL,
  PRIMARY KEY (`id`),
  KEY `idx_ie_voucher` (`voucher_id`),
  CONSTRAINT `fk_ie_voucher` FOREIGN KEY (`voucher_id`) REFERENCES `vouchers` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `sync_jobs` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `company_id` BIGINT UNSIGNED NOT NULL,
  `job_type` ENUM('FULL', 'INCREMENTAL', 'MANUAL', 'SCHEDULED') NOT NULL,
  `direction` ENUM('TALLY_TO_CLOUD', 'CLOUD_TO_TALLY', 'BIDIRECTIONAL') NOT NULL,
  `status` ENUM('PENDING', 'RUNNING', 'COMPLETED', 'FAILED', 'PAUSED') NOT NULL DEFAULT 'PENDING',
  `total_records` INT UNSIGNED NOT NULL DEFAULT 0,
  `processed_records` INT UNSIGNED NOT NULL DEFAULT 0,
  `failed_records` INT UNSIGNED NOT NULL DEFAULT 0,
  `started_at` DATETIME(3) NULL,
  `completed_at` DATETIME(3) NULL,
  `error_message` TEXT NULL,
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  KEY `idx_sync_jobs_company` (`company_id`, `status`),
  CONSTRAINT `fk_sync_jobs_company` FOREIGN KEY (`company_id`) REFERENCES `tally_companies` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `sync_records` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `customer_id` BIGINT UNSIGNED NOT NULL,
  `company_id` BIGINT UNSIGNED NOT NULL,
  `integration_id` VARCHAR(128) NOT NULL,
  `source_system` VARCHAR(32) NOT NULL,
  `source_record_id` VARCHAR(128) NOT NULL,
  `record_type` VARCHAR(64) NOT NULL,
  `operation_type` ENUM('CREATE', 'UPDATE', 'DELETE') NOT NULL,
  `sync_status` ENUM('PENDING', 'IN_PROGRESS', 'COMPLETED', 'FAILED', 'CONFLICT') NOT NULL DEFAULT 'PENDING',
  `retry_count` INT UNSIGNED NOT NULL DEFAULT 0,
  `payload_hash` VARCHAR(64) NULL,
  `created_timestamp` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  `modified_timestamp` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_sync_records_integration` (`company_id`, `integration_id`),
  KEY `idx_sync_records_status` (`company_id`, `sync_status`)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `sync_conflicts` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `company_id` BIGINT UNSIGNED NOT NULL,
  `record_type` VARCHAR(64) NOT NULL,
  `source_record_id` VARCHAR(128) NOT NULL,
  `tally_payload_json` JSON NOT NULL,
  `cloud_payload_json` JSON NOT NULL,
  `resolution_status` ENUM('OPEN', 'RESOLVED_TALLY', 'RESOLVED_CLOUD', 'IGNORED') NOT NULL DEFAULT 'OPEN',
  `resolved_by` VARCHAR(150) NULL,
  `resolved_at` DATETIME(3) NULL,
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  KEY `idx_conflicts_company_status` (`company_id`, `resolution_status`)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `import_queue` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `company_id` BIGINT UNSIGNED NOT NULL,
  `integration_id` VARCHAR(128) NOT NULL,
  `record_type` VARCHAR(64) NOT NULL,
  `operation_type` ENUM('CREATE', 'UPDATE') NOT NULL,
  `payload_json` JSON NOT NULL,
  `status` ENUM('PENDING', 'PROCESSING', 'IMPORTED', 'FAILED') NOT NULL DEFAULT 'PENDING',
  `retry_count` INT UNSIGNED NOT NULL DEFAULT 0,
  `tally_reference` VARCHAR(128) NULL,
  `error_code` VARCHAR(64) NULL,
  `error_message` TEXT NULL,
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  `updated_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_import_queue_integration` (`company_id`, `integration_id`),
  KEY `idx_import_queue_status` (`company_id`, `status`)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `export_queue` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `company_id` BIGINT UNSIGNED NOT NULL,
  `integration_id` VARCHAR(128) NOT NULL,
  `record_type` VARCHAR(64) NOT NULL,
  `payload_json` JSON NOT NULL,
  `status` ENUM('PENDING', 'PROCESSING', 'EXPORTED', 'FAILED') NOT NULL DEFAULT 'PENDING',
  `retry_count` INT UNSIGNED NOT NULL DEFAULT 0,
  `error_code` VARCHAR(64) NULL,
  `error_message` TEXT NULL,
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  `updated_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_export_queue_integration` (`company_id`, `integration_id`),
  KEY `idx_export_queue_status` (`company_id`, `status`)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `error_logs` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `company_id` BIGINT UNSIGNED NULL,
  `error_code` VARCHAR(64) NOT NULL,
  `source_module` VARCHAR(100) NOT NULL,
  `message` TEXT NOT NULL,
  `details_json` JSON NULL,
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  KEY `idx_error_logs_code` (`error_code`, `created_at`)
) ENGINE=InnoDB;
