-- FSS Tally Connector - Phase 10.4: Customer Onboarding, Serial Unlock & Password Login
-- Target: MySQL 8.4 (fss_connector_platform)
USE `fss_connector_platform`;

ALTER TABLE `customers`
  ADD COLUMN `contact_name` VARCHAR(150) NULL AFTER `company_name`,
  ADD COLUMN `tally_serial_number` VARCHAR(64) NULL AFTER `contact_phone`,
  ADD COLUMN `location` VARCHAR(150) NULL AFTER `tally_serial_number`,
  ADD UNIQUE KEY `uk_customers_tally_serial` (`tally_serial_number`);

ALTER TABLE `users`
  ADD COLUMN `failed_login_attempts` INT UNSIGNED NOT NULL DEFAULT 0 AFTER `is_active`,
  ADD COLUMN `locked_until` DATETIME(3) NULL AFTER `failed_login_attempts`;

CREATE TABLE IF NOT EXISTS `password_setup_tokens` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `customer_id` BIGINT UNSIGNED NOT NULL,
  `token_hash` VARCHAR(128) NOT NULL,
  `expires_at` DATETIME(3) NOT NULL,
  `used_at` DATETIME(3) NULL,
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_pst_token_hash` (`token_hash`),
  KEY `idx_pst_customer` (`customer_id`),
  CONSTRAINT `fk_pst_customer` FOREIGN KEY (`customer_id`) REFERENCES `customers` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;
