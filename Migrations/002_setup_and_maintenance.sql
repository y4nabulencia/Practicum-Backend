-- System Settings Table
CREATE TABLE IF NOT EXISTS system_settings (
    id INT PRIMARY KEY AUTO_INCREMENT,
    setting_key VARCHAR(100) UNIQUE NOT NULL,
    setting_value TEXT,
    setting_type VARCHAR(50) DEFAULT 'string',
    is_encrypted BOOLEAN DEFAULT FALSE,
    updated_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    updated_by VARCHAR(100),
    INDEX idx_setting_key (setting_key)
);

-- Maintenance History Table
CREATE TABLE IF NOT EXISTS maintenance_history (
    id INT PRIMARY KEY AUTO_INCREMENT,
    started_at TIMESTAMP NULL,
    ended_at TIMESTAMP NULL,
    scheduled_start TIMESTAMP NULL,
    scheduled_end TIMESTAMP NULL,
    reason TEXT,
    message TEXT,
    is_scheduled BOOLEAN DEFAULT FALSE,
    initiated_by VARCHAR(100),
    status VARCHAR(50) DEFAULT 'pending',
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    INDEX idx_status (status),
    INDEX idx_started_at (started_at)
);

-- Insert default system settings
INSERT INTO system_settings (setting_key, setting_value, setting_type) VALUES
('setup_completed', 'false', 'boolean'),
('maintenance_mode', 'false', 'boolean'),
('maintenance_message', 'System is currently under maintenance. Please check back later.', 'string'),
('allow_admin_bypass', 'true', 'boolean')
ON DUPLICATE KEY UPDATE setting_key=setting_key;
