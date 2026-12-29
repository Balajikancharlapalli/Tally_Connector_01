-- FSS Tally Connector - Central Platform Database Schema
-- Database: fss_connector_platform
-- Engine: MySQL 8.0+ / MariaDB 10.6+

CREATE DATABASE IF NOT EXISTS `fss_connector_platform`
  CHARACTER SET utf8mb4
  COLLATE utf8mb4_unicode_ci;

USE `fss_connector_platform`;

CREATE TABLE IF NOT EXISTS `customers` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `customer_code` VARCHAR(64) NOT NULL,
  `company_name` VARCHAR(255) NOT NULL,
  `contact_email` VARCHAR(255) NOT NULL,
  `contact_phone` VARCHAR(32) NULL,
  `status` ENUM('PENDING', 'APPROVED', 'SUSPENDED', 'REVOKED') NOT NULL DEFAULT 'PENDING',
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  `updated_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_customers_code` (`customer_code`),
  UNIQUE KEY `uk_customers_email` (`contact_email`)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `users` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `customer_id` BIGINT UNSIGNED NOT NULL,
  `email` VARCHAR(255) NOT NULL,
  `password_hash` VARCHAR(255) NOT NULL,
  `full_name` VARCHAR(150) NOT NULL,
  `role` ENUM('ADMIN', 'CUSTOMER_ADMIN', 'OPERATOR', 'VIEWER') NOT NULL DEFAULT 'CUSTOMER_ADMIN',
  `is_active` TINYINT(1) NOT NULL DEFAULT 1,
  `refresh_token_hash` VARCHAR(255) NULL,
  `refresh_token_expires_at` DATETIME(3) NULL,
  `last_login_at` DATETIME(3) NULL,
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  `updated_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_users_email` (`email`),
  KEY `idx_users_customer` (`customer_id`),
  CONSTRAINT `fk_users_customer` FOREIGN KEY (`customer_id`) REFERENCES `customers` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `licences` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `customer_id` BIGINT UNSIGNED NOT NULL,
  `licence_key` VARCHAR(128) NOT NULL,
  `plan_name` VARCHAR(64) NOT NULL DEFAULT 'STANDARD',
  `max_devices` INT UNSIGNED NOT NULL DEFAULT 3,
  `max_companies` INT UNSIGNED NOT NULL DEFAULT 5,
  `status` ENUM('ACTIVE', 'SUSPENDED', 'EXPIRED', 'REVOKED') NOT NULL DEFAULT 'ACTIVE',
  `issued_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  `expires_at` DATETIME(3) NOT NULL,
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  `updated_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_licences_key` (`licence_key`),
  KEY `idx_licences_customer` (`customer_id`),
  CONSTRAINT `fk_licences_customer` FOREIGN KEY (`customer_id`) REFERENCES `customers` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `devices` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `customer_id` BIGINT UNSIGNED NOT NULL,
  `licence_id` BIGINT UNSIGNED NOT NULL,
  `device_id` VARCHAR(128) NOT NULL,
  `device_name` VARCHAR(150) NOT NULL,
  `machine_fingerprint` VARCHAR(255) NOT NULL,
  `os_version` VARCHAR(100) NULL,
  `connector_version` VARCHAR(32) NULL,
  `status` ENUM('ACTIVE', 'REVOKED') NOT NULL DEFAULT 'ACTIVE',
  `last_seen_at` DATETIME(3) NULL,
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  `updated_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_devices_device_id` (`device_id`),
  KEY `idx_devices_customer` (`customer_id`),
  CONSTRAINT `fk_devices_customer` FOREIGN KEY (`customer_id`) REFERENCES `customers` (`id`) ON DELETE CASCADE,
  CONSTRAINT `fk_devices_licence` FOREIGN KEY (`licence_id`) REFERENCES `licences` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `customer_databases` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `customer_id` BIGINT UNSIGNED NOT NULL,
  `db_host` VARCHAR(255) NOT NULL DEFAULT 'localhost',
  `db_port` INT UNSIGNED NOT NULL DEFAULT 3306,
  `db_name` VARCHAR(128) NOT NULL,
  `db_user` VARCHAR(128) NOT NULL,
  `db_password_encrypted` TEXT NOT NULL,
  `is_provisioned` TINYINT(1) NOT NULL DEFAULT 0,
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  `updated_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_customer_db_customer` (`customer_id`),
  UNIQUE KEY `uk_customer_db_name` (`db_name`),
  CONSTRAINT `fk_customer_db_customer` FOREIGN KEY (`customer_id`) REFERENCES `customers` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `company_registry` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `customer_id` BIGINT UNSIGNED NOT NULL,
  `company_guid` VARCHAR(128) NOT NULL,
  `company_name` VARCHAR(255) NOT NULL,
  `tally_version` ENUM('TallyPrime', 'TallyERP9', 'Unknown') NOT NULL DEFAULT 'Unknown',
  `books_from` DATE NULL,
  `gstin` VARCHAR(20) NULL,
  `is_verified` TINYINT(1) NOT NULL DEFAULT 0,
  `is_active` TINYINT(1) NOT NULL DEFAULT 1,
  `last_sync_at` DATETIME(3) NULL,
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  `updated_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_company_customer_guid` (`customer_id`, `company_guid`),
  CONSTRAINT `fk_company_customer` FOREIGN KEY (`customer_id`) REFERENCES `customers` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `api_credentials` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `customer_id` BIGINT UNSIGNED NOT NULL,
  `api_key` VARCHAR(128) NOT NULL,
  `api_secret_hash` VARCHAR(255) NOT NULL,
  `label` VARCHAR(100) NULL,
  `is_active` TINYINT(1) NOT NULL DEFAULT 1,
  `expires_at` DATETIME(3) NULL,
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_api_key` (`api_key`),
  KEY `idx_api_cred_customer` (`customer_id`),
  CONSTRAINT `fk_api_cred_customer` FOREIGN KEY (`customer_id`) REFERENCES `customers` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS `audit_logs` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `customer_id` BIGINT UNSIGNED NULL,
  `user_id` BIGINT UNSIGNED NULL,
  `device_id` VARCHAR(128) NULL,
  `action` VARCHAR(100) NOT NULL,
  `resource_type` VARCHAR(100) NULL,
  `resource_id` VARCHAR(128) NULL,
  `ip_address` VARCHAR(45) NULL,
  `details_json` JSON NULL,
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  KEY `idx_audit_customer_time` (`customer_id`, `created_at`),
  KEY `idx_audit_action` (`action`)
) ENGINE=InnoDB;
