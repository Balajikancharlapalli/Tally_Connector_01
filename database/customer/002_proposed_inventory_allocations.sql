-- Proposed Schema Addition (NOT applied to production)
-- Adds batch/godown/tracking inventory allocations linked to inventory_entries

CREATE TABLE IF NOT EXISTS `inventory_allocations` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `inventory_entry_id` BIGINT UNSIGNED NOT NULL,
  `tally_allocation_guid` VARCHAR(128) NULL,
  `batch_name` VARCHAR(255) NULL,
  `godown_name` VARCHAR(255) NULL,
  `tracking_number` VARCHAR(128) NULL,
  `actual_qty` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
  `billed_qty` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
  `rate` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
  `amount` DECIMAL(18,4) NOT NULL DEFAULT 0.0000,
  PRIMARY KEY (`id`),
  KEY `idx_ia_inventory_entry` (`inventory_entry_id`),
  CONSTRAINT `fk_ia_inventory_entry` FOREIGN KEY (`inventory_entry_id`) REFERENCES `inventory_entries` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;
