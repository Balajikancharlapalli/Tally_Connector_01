-- FSS Tally Connector - Phase 10.3: Persistent Customer Activations
USE `fss_connector_platform`;

CREATE TABLE IF NOT EXISTS `customer_activations` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `customer_id` BIGINT UNSIGNED NOT NULL,
  `serial_number` VARCHAR(64) NOT NULL,
  `email` VARCHAR(255) NOT NULL,
  `activation_hash` VARCHAR(128) NOT NULL,
  `unlock_hash` VARCHAR(128) NULL,
  `stage` ENUM('AWAITING_INITIAL_ACTIVATION', 'AWAITING_UNLOCK_VERIFICATION', 'ACTIVATED', 'REVOKED') NOT NULL DEFAULT 'AWAITING_INITIAL_ACTIVATION',
  `status` ENUM('PENDING', 'COMPLETED', 'EXPIRED', 'REVOKED') NOT NULL DEFAULT 'PENDING',
  `expires_at` DATETIME(3) NOT NULL,
  `verified_at` DATETIME(3) NULL,
  `unlocked_at` DATETIME(3) NULL,
  `created_at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_ca_serial` (`serial_number`),
  KEY `idx_ca_email_stage` (`email`, `stage`),
  CONSTRAINT `fk_ca_customer` FOREIGN KEY (`customer_id`) REFERENCES `customers` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;
