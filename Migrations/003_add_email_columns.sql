-- Add email column to licenses and clients if they don't exist
-- Add email to licenses
SET @dropdown_exists = (SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'licenses' AND COLUMN_NAME = 'email' AND TABLE_SCHEMA = DATABASE());
SET @query = IF(@dropdown_exists = 0, 'ALTER TABLE licenses ADD COLUMN email VARCHAR(255)', 'SELECT 1');
PREPARE stmt FROM @query;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

-- Add email to clients
SET @dropdown_exists = (SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'clients' AND COLUMN_NAME = 'email' AND TABLE_SCHEMA = DATABASE());
SET @query = IF(@dropdown_exists = 0, 'ALTER TABLE clients ADD COLUMN email VARCHAR(255) AFTER password', 'SELECT 1');
PREPARE stmt FROM @query;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;
