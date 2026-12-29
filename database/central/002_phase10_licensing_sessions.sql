-- FSS Tally Connector - Phase 10: Admin Portal, Licensing & Session Management
USE `fss_connector_platform`;

CREATE TABLE IF NOT EXISTS `otp_verifications` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `email` VARCHAR(255) NOT NULL,
  `otp_hash` VARCHAR(128) NOT NULL,
  `attempts` INT UNSIGNED NOT NULL DEFAULT 0,
  `expires_at` DATETIME(3) NOT NULL,
  `verified_at` DATETIME(3) NULL,
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  KEY `idx_otp_email` (`email`, `created_at`)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `product_access` (
  `customer_id` BIGINT UNSIGNED NOT NULL,
  `desktop_enabled` TINYINT(1) NOT NULL DEFAULT 1,
  `mobile_enabled` TINYINT(1) NOT NULL DEFAULT 0,
  `updated_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`customer_id`),
  CONSTRAINT `fk_pa_customer` FOREIGN KEY (`customer_id`) REFERENCES `customers` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `active_sessions` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `customer_id` BIGINT UNSIGNED NOT NULL,
  `product_type` ENUM('DESKTOP', 'MOBILE') NOT NULL,
  `device_id` VARCHAR(128) NOT NULL,
  `session_token_hash` VARCHAR(128) NOT NULL,
  `status` ENUM('ACTIVE', 'REVOKED', 'TRANSFERRED') NOT NULL DEFAULT 'ACTIVE',
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  `updated_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  KEY `idx_sessions_customer_product` (`customer_id`, `product_type`, `status`),
  CONSTRAINT `fk_sessions_customer` FOREIGN KEY (`customer_id`) REFERENCES `customers` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `session_audit_history` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `customer_id` BIGINT UNSIGNED NOT NULL,
  `product_type` ENUM('DESKTOP', 'MOBILE') NOT NULL,
  `action` ENUM('ACTIVATED', 'TRANSFERRED', 'REVOKED', 'SUSPENDED') NOT NULL,
  `from_device_id` VARCHAR(128) NULL,
  `to_device_id` VARCHAR(128) NULL,
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  KEY `idx_session_audit_customer` (`customer_id`, `created_at`),
  CONSTRAINT `fk_session_audit_customer` FOREIGN KEY (`customer_id`) REFERENCES `customers` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;
