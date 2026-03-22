using MySql.Data.MySqlClient;
using LicenseApi.Models;
using Microsoft.AspNetCore.SignalR;

namespace LicenseApi.Services
{
    public partial class LicenseService
    {
        private readonly string connStr;
        private readonly IHubContext<Hubs.NotificationHub> _hubContext;
        private readonly AuditLogService _auditLog;

        public LicenseService(IConfiguration configuration, IHubContext<Hubs.NotificationHub> hubContext, AuditLogService auditLog)
        {
            connStr = configuration.GetConnectionString("DefaultConnection") 
                ?? "server=localhost;userid=root;password=;database=timetable_system";
            _hubContext = hubContext;
            _auditLog = auditLog;
        }

        // Generate a license key
        public string GenerateLicenseKey()
        {
            return Guid.NewGuid().ToString("N").Substring(0, 20).ToUpper();
        }

        // Save a new license
        public async Task SaveLicenseToDBAsync(string licenseKey, string username, string department, DateTime expiryDate, string licenseType)
        {
            using var conn = new MySqlConnection(connStr);
            await conn.OpenAsync();

            // Look up department_id from the departments table
            string deptQuery = "SELECT DepartmentId FROM departments WHERE DepartmentName = @dept LIMIT 1";
            using var deptCmd = new MySqlCommand(deptQuery, conn);
            deptCmd.Parameters.AddWithValue("@dept", department);
            var departmentId = await deptCmd.ExecuteScalarAsync();

            if (departmentId == null)
                throw new Exception($"Department '{department}' not found.");

            string query = @"INSERT INTO licenses 
                     (license_key, assigned_to, department, department_id, expiry_date, license_type) 
                     VALUES (@key, @user, @dept, @deptId, @expiry, @type)";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@key", licenseKey);
            cmd.Parameters.AddWithValue("@user", username);
            cmd.Parameters.AddWithValue("@dept", department);
            cmd.Parameters.AddWithValue("@deptId", departmentId);
            cmd.Parameters.AddWithValue("@expiry", expiryDate);
            cmd.Parameters.AddWithValue("@type", licenseType);
            await cmd.ExecuteNonQueryAsync();

            // Broadcast notification to the department group
            await _hubContext.Clients.Group(departmentId.ToString()!).SendAsync("ReceiveNotification", new 
            {
                Title = "New Voucher Issued",
                Message = $"A new license voucher for '{username}' has been issued to your department.",
                Type = "success"
            });

            // Signal admins to refresh their data
            await _hubContext.Clients.All.SendAsync("AdminDataRefreshed");
        }

        // Update a voucher's details
        public async Task<bool> UpdateVoucherAsync(string licenseKey, VoucherUpdateRequest req)
        {
            using var conn = new MySqlConnection(connStr);
            await conn.OpenAsync();

            // Look up department_id from the departments table
            string deptQuery = "SELECT DepartmentId FROM departments WHERE DepartmentName = @dept LIMIT 1";
            using var deptCmd = new MySqlCommand(deptQuery, conn);
            deptCmd.Parameters.AddWithValue("@dept", req.Department);
            var departmentId = await deptCmd.ExecuteScalarAsync();

            if (departmentId == null)
                throw new Exception($"Department '{req.Department}' not found.");

            string query = "UPDATE licenses SET department = @dept, department_id = @deptId, license_type = @type, expiry_date = @expiry WHERE license_key = @key";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@dept", req.Department);
            cmd.Parameters.AddWithValue("@deptId", departmentId);
            cmd.Parameters.AddWithValue("@type", req.LicenseType);
            cmd.Parameters.AddWithValue("@expiry", (object?)req.ExpiryDate ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@key", licenseKey);

            bool success = await cmd.ExecuteNonQueryAsync() > 0;
            if (success)
            {
                // Notify affected parties
                if (req.LicenseType == "Individual" && !string.IsNullOrEmpty(req.Username) && req.Username != "System Managed")
                {
                    await _hubContext.Clients.Group($"user_{req.Username.ToLower()}").SendAsync("VoucherUpdated", new
                    {
                        Title = "License Updated",
                        Message = "Your license details have been updated by an administrator.",
                        Type = "info"
                    });
                }
                else
                {
                    // For department licenses or system-managed, notify the whole department
                    await _hubContext.Clients.Group(departmentId.ToString()!).SendAsync("VoucherUpdated", new
                    {
                        Title = "Department License Updated",
                        Message = "The department license has been updated.",
                        Type = "info"
                    });
                }

                // Signal admins to refresh their data
                await _hubContext.Clients.All.SendAsync("AdminDataRefreshed");
            }

            return success;
        }

        // Get all licenses
        public List<License> GetAllLicenses()
        {
            var licenses = new List<License>();
            using var conn = new MySqlConnection(connStr);
            conn.Open();

            // 1. Add the is_active column to your query
            string query = "SELECT license_key, assigned_to, department, issue_date, expiry_date, hwid, is_active, department_id, license_type FROM licenses";
            using var cmd = new MySqlCommand(query, conn);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                // 2. Read the integer value and convert it to a boolean
                var isActiveDbValue = Convert.ToInt32(reader["is_active"]);
                bool isActiveStatus = isActiveDbValue == 1;

                licenses.Add(new License
                {
                    LicenseKey = reader["license_key"].ToString()!,
                    Username = reader["assigned_to"].ToString()!,
                    Department = reader["department"].ToString()!,
                    IssueDate = Convert.ToDateTime(reader["issue_date"]),
                    ExpiryDate = Convert.ToDateTime(reader["expiry_date"]),
                    HWID = reader["hwid"] == DBNull.Value ? "" : reader["hwid"].ToString()!,
                    IsActive = isActiveStatus,
                    DepartmentId = reader["department_id"] == DBNull.Value ? string.Empty : reader["department_id"].ToString()!,
                    LicenseType = reader["license_type"]?.ToString() ?? "Individual"
                });
            }
            return licenses;
        }

        public async Task<License?> GetActiveLicenseForDepartmentAsync(string departmentId)
        {
            using var conn = new MySqlConnection(connStr);
            await conn.OpenAsync();

            string query = @"SELECT license_key, assigned_to, department, issue_date, expiry_date, hwid, is_active, department_id, license_type 
                             FROM licenses 
                             WHERE department_id = @DeptId AND is_active = 1 AND expiry_date > @Now 
                             LIMIT 1";

            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@DeptId", departmentId);
            cmd.Parameters.AddWithValue("@Now", DateTime.UtcNow);

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new License
                {
                    LicenseKey = reader["license_key"].ToString()!,
                    Username = reader["assigned_to"].ToString()!,
                    Department = reader["department"].ToString()!,
                    IssueDate = Convert.ToDateTime(reader["issue_date"]),
                    ExpiryDate = Convert.ToDateTime(reader["expiry_date"]),
                    HWID = reader["hwid"] == DBNull.Value ? string.Empty : reader["hwid"].ToString()!,
                    IsActive = true,
                    DepartmentId = reader["department_id"].ToString()!,
                    LicenseType = reader["license_type"]?.ToString() ?? "Individual"
                };
            }
            return null;
        }

        public License? GetLicenseByKey(string licenseKey)
        {
            using var conn = new MySqlConnection(connStr);
            conn.Open();

            string query = @"SELECT license_key, assigned_to, department, issue_date, expiry_date, hwid, is_active, department_id, license_type 
                     FROM licenses 
                     WHERE license_key = @LicenseKey";

            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@LicenseKey", licenseKey);

            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                return new License
                {
                    LicenseKey = reader["license_key"].ToString()!,
                    Username = reader["assigned_to"].ToString()!,
                    Department = reader["department"].ToString()!,
                    IssueDate = Convert.ToDateTime(reader["issue_date"]),
                    ExpiryDate = Convert.ToDateTime(reader["expiry_date"]),
                    HWID = reader["hwid"] == DBNull.Value ? string.Empty : reader["hwid"].ToString()!,
                    IsActive = reader["is_active"] != DBNull.Value && Convert.ToInt32(reader["is_active"]) == 1,
                    DepartmentId = reader["department_id"] == DBNull.Value ? string.Empty : reader["department_id"].ToString()!,
                    LicenseType = reader["license_type"]?.ToString() ?? "Individual"
                };
            }
            return null;
        }


        public async Task<bool> UpdateLicenseStatusAsync(string licenseKey, bool isActive)
        {
            using var conn = new MySqlConnection(connStr);
            await conn.OpenAsync();

            // Fetch license to get department info for notification
            var license = GetLicenseByKey(licenseKey);

            var query = "UPDATE licenses SET is_active=@active WHERE license_key=@key";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@active", isActive ? 1 : 0);
            cmd.Parameters.AddWithValue("@key", licenseKey);
            bool success = await cmd.ExecuteNonQueryAsync() > 0;

            if (success && license != null)
            {
                // Sync status to the clients table
                string userSyncQuery = "";
                if (license.LicenseType == "Individual")
                {
                    userSyncQuery = "UPDATE clients SET is_active = @active WHERE username = @user";
                }
                else if (license.LicenseType == "Department")
                {
                    userSyncQuery = "UPDATE clients SET is_active = @active WHERE DepartmentId = @deptId AND account_type = 'Department'";
                }

                using var syncCmd = new MySqlCommand(userSyncQuery, conn);
                syncCmd.Parameters.AddWithValue("@active", isActive ? 1 : 0);
                syncCmd.Parameters.AddWithValue("@user", license.Username);
                syncCmd.Parameters.AddWithValue("@deptId", license.DepartmentId);
                await syncCmd.ExecuteNonQueryAsync();

                if (!isActive)
                {
                    // If revoked, send a high-priority "Kill Switch" signal to the specific user
                    await _hubContext.Clients.Group($"user_{license.Username.ToLower()}").SendAsync("AccountSuspended", new 
                    {
                        Title = "License Suspended",
                        Message = "Your license has been suspended or revoked. Please contact administration.",
                        Type = "error"
                    });
                }

                string statusText = isActive ? "Restored" : "Revoked";
                await _hubContext.Clients.Group(license.DepartmentId).SendAsync("ReceiveNotification", new 
                {
                    Title = $"Voucher {statusText}",
                    Message = $"License voucher assigned to '{license.Username}' has been {statusText.ToLower()}.",
                    Type = isActive ? "success" : "warning"
                });

                // Signal admins to refresh their data
                await _hubContext.Clients.All.SendAsync("AdminDataRefreshed");
            }

            return success;
        }

        public async Task<License?> GetLicenseByUsernameAsync(string username)
        {
            using var conn = new MySqlConnection(connStr);
            await conn.OpenAsync();

            string query = @"
                SELECT l.license_key, l.assigned_to, l.department, l.issue_date, l.expiry_date, l.hwid, l.is_active, l.department_id, l.license_type 
                FROM licenses l
                WHERE 
                    LOWER(l.assigned_to) = LOWER(@Username) 
                    OR 
                    (l.department_id IN (SELECT DepartmentId FROM clients WHERE username = @Username AND account_type = 'Department') 
                     AND l.license_type = 'Department')
                LIMIT 1";

            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Username", username);

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new License
                {
                    LicenseKey = reader["license_key"].ToString()!,
                    Username = reader["assigned_to"].ToString()!,
                    Department = reader["department"].ToString()!,
                    IssueDate = Convert.ToDateTime(reader["issue_date"]),
                    ExpiryDate = Convert.ToDateTime(reader["expiry_date"]),
                    HWID = reader["hwid"] == DBNull.Value ? string.Empty : reader["hwid"].ToString()!,
                    IsActive = reader["is_active"] != DBNull.Value && Convert.ToInt32(reader["is_active"]) == 1,
                    DepartmentId = reader["department_id"] == DBNull.Value ? string.Empty : reader["department_id"].ToString()!,
                    LicenseType = reader["license_type"]?.ToString() ?? "Individual"
                };
            }
            return null;
        }

        public bool AssignHwidToLicense(string licenseKey, string hwid)
        {
            using var conn = new MySqlConnection(connStr);
            conn.Open();
            string query = "UPDATE licenses SET hwid = @HWID WHERE license_key = @LicenseKey";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@HWID", hwid);
            cmd.Parameters.AddWithValue("@LicenseKey", licenseKey);
            return cmd.ExecuteNonQuery() > 0;
        }

        // validate license for key and department
        public bool ValidateLicenseWithDepartment(string licenseKey, string department)
        {
            using var conn = new MySqlConnection(connStr);
            conn.Open();

            string query = @"SELECT COUNT(*) 
                 FROM licenses 
                 WHERE license_key = @LicenseKey 
                 AND department_id = (
                     SELECT DepartmentId FROM departments WHERE DepartmentName = @Department LIMIT 1
                 )";

            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@LicenseKey", licenseKey);
            cmd.Parameters.AddWithValue("@Department", department);

            int count = Convert.ToInt32(cmd.ExecuteScalar());
            return count > 0;
        }

        public User? GetUserByCredentials(string username, string password)
        {
            using var conn = new MySqlConnection(connStr);
            conn.Open();

            var query = @"
        SELECT c.username, c.DepartmentId, d.DepartmentName, d.Category as DepartmentCategory, c.role, c.account_type, c.last_hwid, c.is_active, c.expiry_date, c.license_key
        FROM clients c
        LEFT JOIN departments d ON c.DepartmentId = d.DepartmentId
        WHERE c.username = @Username AND c.password = @Password";

            var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Username", username);
            cmd.Parameters.AddWithValue("@Password", password);

            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                var expiryDate = reader["expiry_date"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(reader["expiry_date"]);
                
                // Block if expired
                if (expiryDate.HasValue && expiryDate.Value < DateTime.UtcNow)
                {
                    return null; // Or throw custom "expired" exception
                }

                return new User
                {
                    Username = reader["username"]?.ToString() ?? string.Empty,
                    DepartmentId = reader["DepartmentId"]?.ToString() ?? string.Empty,
                    DepartmentName = reader["DepartmentName"]?.ToString() ?? string.Empty,
                    Role = reader["role"]?.ToString() ?? "Manager",
                    AccountType = reader["account_type"]?.ToString() ?? "Individual",
                    LastHwid = reader["last_hwid"]?.ToString() ?? string.Empty,
                    IsActive = reader["is_active"] != DBNull.Value && Convert.ToInt32(reader["is_active"]) == 1,
                    ExpiryDate = expiryDate,
                    LicenseKey = reader["license_key"]?.ToString() ?? string.Empty,
                    DepartmentCategory = reader["DepartmentCategory"]?.ToString()
                };
            }
            return null;
        }

        public bool CreateUser(string username, string password, string departmentId, string accountType = "Individual", DateTime? expiryDate = null)
        {
            using var conn = new MySqlConnection(connStr);
            conn.Open();

            // Default expiry to 1 year if not provided
            var finalExpiry = expiryDate ?? DateTime.UtcNow.AddYears(1);

            var cmd = new MySqlCommand("INSERT INTO clients (username, password, DepartmentId, role, account_type, is_active, expiry_date) VALUES (@Username, @Password, @DeptId, 'Manager', @AccountType, 1, @Expiry)", conn);
            cmd.Parameters.AddWithValue("@Username", username);
            cmd.Parameters.AddWithValue("@Password", password);
            cmd.Parameters.AddWithValue("@DeptId", departmentId);
            cmd.Parameters.AddWithValue("@AccountType", accountType);
            cmd.Parameters.AddWithValue("@Expiry", finalExpiry);

            return cmd.ExecuteNonQuery() > 0;
        }

        public bool UserExists(string username)
        {
            using var conn = new MySqlConnection(connStr);
            conn.Open();

            var cmd = new MySqlCommand("SELECT COUNT(*) FROM clients WHERE username = @Username", conn);
            cmd.Parameters.AddWithValue("@Username", username);

            return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
        }

        public bool UpdateUserHwid(string username, string hwid)
        {
            using var conn = new MySqlConnection(connStr);
            conn.Open();
            var query = "UPDATE clients SET last_hwid = @HWID WHERE username = @Username";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@HWID", hwid);
            cmd.Parameters.AddWithValue("@Username", username);
            return cmd.ExecuteNonQuery() > 0;
        }

        public async Task<int> RunRenameMigrationAsync()
        {
            using var conn = new MySqlConnection(connStr);
            await conn.OpenAsync();
            
            int totalUpdated = 0;
            
            // Update licenses table
            try {
                string query1 = "UPDATE licenses SET license_type = 'Department' WHERE license_type = 'Corporate'";
                using var cmd1 = new MySqlCommand(query1, conn);
                totalUpdated += await cmd1.ExecuteNonQueryAsync();
            } catch { /* Might already be updated or column missing */ }
            
            // Update clients table
            try {
                string query2 = "UPDATE clients SET account_type = 'Department' WHERE account_type = 'Corporate'";
                using var cmd2 = new MySqlCommand(query2, conn);
                totalUpdated += await cmd2.ExecuteNonQueryAsync();
            } catch { /* Might already be updated or column missing */ }

            // Add is_active column to clients if not exists
            try {
                string query3 = "ALTER TABLE clients ADD COLUMN is_active TINYINT(1) DEFAULT 1";
                using var cmd3 = new MySqlCommand(query3, conn);
                await cmd3.ExecuteNonQueryAsync();
            } catch { /* Column might already exist */ }

            // Sync statuses
            try {
                // Initial sync: set user status based on their assigned license status
                string query4 = "UPDATE clients c JOIN licenses l ON c.username = l.assigned_to SET c.is_active = l.is_active WHERE l.license_type = 'Individual'";
                using var cmd4 = new MySqlCommand(query4, conn);
                await cmd4.ExecuteNonQueryAsync();

                // Initial sync for department users
                string query5 = "UPDATE clients c JOIN licenses l ON c.department_id = l.department_id SET c.is_active = l.is_active WHERE l.license_type = 'Department'";
                using var cmd5 = new MySqlCommand(query5, conn);
                await cmd5.ExecuteNonQueryAsync();
            } catch { /* Sync might fail if schema not ready */ }

            // Create appeals table
            try {
                string query6 = @"CREATE TABLE IF NOT EXISTS license_appeals (
                    id INT AUTO_INCREMENT PRIMARY KEY,
                    username VARCHAR(255) NOT NULL,
                    license_key VARCHAR(255) NOT NULL,
                    reason TEXT NOT NULL,
                    status VARCHAR(50) DEFAULT 'Pending',
                    account_type VARCHAR(50),
                    admin_notes TEXT,
                    created_at DATETIME DEFAULT CURRENT_TIMESTAMP,
                    updated_at DATETIME DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP
                )";
                using var cmd6 = new MySqlCommand(query6, conn);
                await cmd6.ExecuteNonQueryAsync();

                // Add account_type column if table already exists but column doesn't
                try {
                    string queryAddCol = "ALTER TABLE license_appeals ADD COLUMN IF NOT EXISTS account_type VARCHAR(50)";
                    using var cmdAddCol = new MySqlCommand(queryAddCol, conn);
                    await cmdAddCol.ExecuteNonQueryAsync();
                } catch { /* Might fail on older MySQL or if column exists */ }
            } catch { /* Table creation failed */ }

            // Create user_notifications table
            try {
                string query7 = @"CREATE TABLE IF NOT EXISTS user_notifications (
                    id INT AUTO_INCREMENT PRIMARY KEY,
                    username VARCHAR(255) NOT NULL,
                    title VARCHAR(255) NOT NULL,
                    message TEXT NOT NULL,
                    type VARCHAR(50) DEFAULT 'info',
                    is_read TINYINT(1) DEFAULT 0,
                    timestamp DATETIME DEFAULT CURRENT_TIMESTAMP
                )";
                using var cmd7 = new MySqlCommand(query7, conn);
                await cmd7.ExecuteNonQueryAsync();
            } catch { /* Table creation failed */ }

            // Add settings columns to clients table if they don't exist
            string[] cols = { 
                "dark_mode TINYINT(1) DEFAULT 0", 
                "accent_color VARCHAR(7) DEFAULT '#1e40af'",
                "selected_font VARCHAR(100) DEFAULT 'Outfit'",
                "sidebar_collapsed TINYINT(1) DEFAULT 0",
                "notif_upcoming TINYINT(1) DEFAULT 1",
                "notif_halfway TINYINT(1) DEFAULT 1",
                "notif_ending TINYINT(1) DEFAULT 1",
                "notif_finished TINYINT(1) DEFAULT 1",
                "show_project_calendar TINYINT(1) DEFAULT 1"
            };

            foreach (var col in cols) {
                try {
                    string colName = col.Split(' ')[0];
                    string addColQuery = $"ALTER TABLE clients ADD COLUMN {col}";
                    using var addColCmd = new MySqlCommand(addColQuery, conn);
                    await addColCmd.ExecuteNonQueryAsync();
                } catch { /* Column likely exists */ }
            }
            
            return totalUpdated;
        }

        public async Task<UserSettings?> GetUserSettingsAsync(string username)
        {
            await RunRenameMigrationAsync(); // Ensure columns exist
            using var conn = new MySqlConnection(connStr);
            await conn.OpenAsync();
            string query = "SELECT username, dark_mode, accent_color, selected_font, sidebar_collapsed, notif_upcoming, notif_halfway, notif_ending, notif_finished, show_project_calendar FROM clients WHERE username = @User";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@User", username);
            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new UserSettings
                {
                    Username = reader["username"].ToString()!,
                    DarkMode = Convert.ToInt32(reader["dark_mode"]) == 1,
                    AccentColor = reader["accent_color"].ToString()!,
                    SelectedFont = reader["selected_font"].ToString()!,
                    SidebarCollapsed = Convert.ToInt32(reader["sidebar_collapsed"]) == 1,
                    NotificationUpcoming = Convert.ToInt32(reader["notif_upcoming"]) == 1,
                    NotificationHalfway = Convert.ToInt32(reader["notif_halfway"]) == 1,
                    NotificationEnding = Convert.ToInt32(reader["notif_ending"]) == 1,
                    NotificationFinished = Convert.ToInt32(reader["notif_finished"]) == 1,
                    ShowProjectCalendar = Convert.ToInt32(reader["show_project_calendar"]) == 1
                };
            }
            return null;
        }

        public async Task SaveUserSettingsAsync(UserSettings s)
        {
            using var conn = new MySqlConnection(connStr);
            await conn.OpenAsync();
            string query = @"UPDATE clients SET 
                dark_mode = @dark, 
                accent_color = @accent, 
                selected_font = @font, 
                sidebar_collapsed = @sidebar,
                notif_upcoming = @up,
                notif_halfway = @half,
                notif_ending = @end,
                notif_finished = @fin,
                show_project_calendar = @showCal
                WHERE username = @user";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@dark", s.DarkMode ? 1 : 0);
            cmd.Parameters.AddWithValue("@accent", s.AccentColor);
            cmd.Parameters.AddWithValue("@font", s.SelectedFont);
            cmd.Parameters.AddWithValue("@sidebar", s.SidebarCollapsed ? 1 : 0);
            cmd.Parameters.AddWithValue("@up", s.NotificationUpcoming ? 1 : 0);
            cmd.Parameters.AddWithValue("@half", s.NotificationHalfway ? 1 : 0);
            cmd.Parameters.AddWithValue("@end", s.NotificationEnding ? 1 : 0);
            cmd.Parameters.AddWithValue("@fin", s.NotificationFinished ? 1 : 0);
            cmd.Parameters.AddWithValue("@showCal", s.ShowProjectCalendar ? 1 : 0);
            cmd.Parameters.AddWithValue("@user", s.Username);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task<List<NotificationHistoryItem>> GetNotificationHistoryAsync(string username)
        {
            var list = new List<NotificationHistoryItem>();
            using var conn = new MySqlConnection(connStr);
            await conn.OpenAsync();
            string query = "SELECT * FROM user_notifications WHERE username = @User ORDER BY timestamp DESC LIMIT 50";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@User", username);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new NotificationHistoryItem
                {
                    Id = Convert.ToInt32(reader["id"]),
                    Username = reader["username"].ToString()!,
                    Title = reader["title"].ToString()!,
                    Message = reader["message"].ToString()!,
                    Type = reader["type"].ToString()!,
                    IsRead = Convert.ToInt32(reader["is_read"]) == 1,
                    Timestamp = Convert.ToDateTime(reader["timestamp"])
                });
            }
            return list;
        }

        public async Task AddNotificationAsync(NotificationHistoryItem item)
        {
            using var conn = new MySqlConnection(connStr);
            await conn.OpenAsync();
            string query = "INSERT INTO user_notifications (username, title, message, type, is_read) VALUES (@user, @title, @msg, @type, @read)";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@user", item.Username);
            cmd.Parameters.AddWithValue("@title", item.Title);
            cmd.Parameters.AddWithValue("@msg", item.Message);
            cmd.Parameters.AddWithValue("@type", item.Type);
            cmd.Parameters.AddWithValue("@read", item.IsRead ? 1 : 0);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task MarkNotificationsAsReadAsync(string username)
        {
            using var conn = new MySqlConnection(connStr);
            await conn.OpenAsync();
            string query = "UPDATE user_notifications SET is_read = 1 WHERE username = @user";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@user", username);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task SubmitAppealAsync(string username, string licenseKey, string reason, string? accountType)
        {
            using var conn = new MySqlConnection(connStr);
            await conn.OpenAsync();

            string query = "INSERT INTO license_appeals (username, license_key, reason, account_type) VALUES (@User, @Key, @Reason, @AccountType)";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@User", username);
            cmd.Parameters.AddWithValue("@Key", licenseKey);
            cmd.Parameters.AddWithValue("@Reason", reason);
            cmd.Parameters.AddWithValue("@AccountType", (object?)accountType ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();

            // Notify admins that a new appeal has arrived
            await _hubContext.Clients.All.SendAsync("NewAppealSubmitted");
        }

        public async Task<List<LicenseAppeal>> GetAppealsAsync()
        {
            var list = new List<LicenseAppeal>();
            using var conn = new MySqlConnection(connStr);
            await conn.OpenAsync();

            string query = "SELECT * FROM license_appeals ORDER BY created_at DESC";
            using var cmd = new MySqlCommand(query, conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new LicenseAppeal
                {
                    Id = Convert.ToInt32(reader["id"]),
                    Username = reader["username"].ToString()!,
                    LicenseKey = reader["license_key"].ToString()!,
                    Reason = reader["reason"].ToString()!,
                    Status = reader["status"].ToString()!,
                    AccountType = reader["account_type"] == DBNull.Value ? null : reader["account_type"].ToString(),
                    AdminNotes = reader["admin_notes"] == DBNull.Value ? string.Empty : reader["admin_notes"].ToString()!,
                    CreatedAt = Convert.ToDateTime(reader["created_at"]),
                    UpdatedAt = Convert.ToDateTime(reader["updated_at"])
                });
            }
            return list;
        }

        public async Task ResolveAppealAsync(int appealId, string status, string adminNotes)
        {
            using var conn = new MySqlConnection(connStr);
            await conn.OpenAsync();

            string query = "UPDATE license_appeals SET status = @Status, admin_notes = @Notes WHERE id = @Id";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Status", status);
            cmd.Parameters.AddWithValue("@Notes", (object?)adminNotes ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Id", appealId);
            await cmd.ExecuteNonQueryAsync();

            // If resolved, automatically restore the license
            if (status.Equals("Resolved", StringComparison.OrdinalIgnoreCase))
            {
                string getLicenseKeyQuery = "SELECT license_key FROM license_appeals WHERE id = @Id";
                using var getCmd = new MySqlCommand(getLicenseKeyQuery, conn);
                getCmd.Parameters.AddWithValue("@Id", appealId);
                var licenseKey = (await getCmd.ExecuteScalarAsync())?.ToString();

                if (!string.IsNullOrEmpty(licenseKey))
                {
                    await UpdateLicenseStatusAsync(licenseKey, true);

                    // Also get username for notification
                    string getUsernameQuery = "SELECT username FROM license_appeals WHERE id = @Id";
                    using var userCmd = new MySqlCommand(getUsernameQuery, conn);
                    userCmd.Parameters.AddWithValue("@Id", appealId);
                    var username = (await userCmd.ExecuteScalarAsync())?.ToString();

                    if (!string.IsNullOrEmpty(username))
                    {
                        await AddNotificationAsync(new NotificationHistoryItem
                        {
                            Username = username,
                            Title = "Appeal Approved",
                            Message = $"Your appeal has been approved. Admin notes: {adminNotes ?? "None"}",
                            Type = "success"
                        });
                    }
                }
            }
            else if (status.Equals("Rejected", StringComparison.OrdinalIgnoreCase))
            {
                string getUsernameQuery = "SELECT username FROM license_appeals WHERE id = @Id";
                using var userCmd = new MySqlCommand(getUsernameQuery, conn);
                userCmd.Parameters.AddWithValue("@Id", appealId);
                var username = (await userCmd.ExecuteScalarAsync())?.ToString();

                if (!string.IsNullOrEmpty(username))
                {
                    await AddNotificationAsync(new NotificationHistoryItem
                    {
                        Username = username,
                        Title = "Appeal Rejected",
                        Message = $"Your appeal has been rejected. Admin notes: {adminNotes ?? "None"}",
                        Type = "error"
                    });
                    
                    await _hubContext.Clients.Group($"user_{username.ToLower()}").SendAsync("AppealResolved", new
                    {
                        Title = "Appeal Rejected",
                        Message = "Your security appeal has been reviewed and rejected.",
                        Type = "error"
                    });
                }
            }

            // Signal admins to refresh their data
            await _hubContext.Clients.All.SendAsync("AdminDataRefreshed");

            // Notify user of the resolution if needed (optional)
        }

        public async Task<User?> GetUserByUsernameAsync(string username)
        {
            var users = await GetAllUsersAsync();
            return users.FirstOrDefault(u => u.Username.Equals(username, StringComparison.OrdinalIgnoreCase));
        }

        public async Task<List<User>> GetAllUsersAsync()
        {
            var users = new List<User>();
            using var conn = new MySqlConnection(connStr);
            await conn.OpenAsync();

            var query = @"
                SELECT c.username, c.DepartmentId, d.DepartmentName, d.Category as DepartmentCategory, c.role, c.account_type, c.last_hwid, c.is_active, c.expiry_date, c.license_key
                FROM clients c
                LEFT JOIN departments d ON c.DepartmentId = d.DepartmentId";

            using var cmd = new MySqlCommand(query, conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                users.Add(new User
                {
                    Username = reader["username"]?.ToString() ?? string.Empty,
                    DepartmentId = reader["DepartmentId"]?.ToString() ?? string.Empty,
                    DepartmentName = reader["DepartmentName"]?.ToString() ?? string.Empty,
                    Role = reader["role"]?.ToString() ?? "Manager",
                    AccountType = reader["account_type"]?.ToString() ?? "Individual",
                    LastHwid = reader["last_hwid"]?.ToString() ?? string.Empty,
                    IsActive = reader["is_active"] != DBNull.Value && Convert.ToInt32(reader["is_active"]) == 1,
                    ExpiryDate = reader["expiry_date"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(reader["expiry_date"]),
                    LicenseKey = reader["license_key"]?.ToString() ?? string.Empty,
                    DepartmentCategory = reader["DepartmentCategory"]?.ToString()
                });
            }
            return users;
        }

        public async Task<bool> UpdateUserAsync(string username, string accountType, string departmentId, string role, DateTime? expiryDate = null)
        {
            using var conn = new MySqlConnection(connStr);
            await conn.OpenAsync();

            string query = "UPDATE clients SET account_type = @AccountType, DepartmentId = @DeptId, role = @Role, expiry_date = @Expiry WHERE username = @Username";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Username", username);
            cmd.Parameters.AddWithValue("@AccountType", accountType);
            cmd.Parameters.AddWithValue("@DeptId", departmentId);
            cmd.Parameters.AddWithValue("@Role", role);
            cmd.Parameters.AddWithValue("@Expiry", (object?)expiryDate ?? DBNull.Value);

            bool success = await cmd.ExecuteNonQueryAsync() > 0;
            if (success)
            {
                // 1. Sync Department Name and Department ID in licenses table
                string deptNameQuery = "SELECT DepartmentName FROM departments WHERE DepartmentId = @DeptId LIMIT 1";
                using var deptNameCmd = new MySqlCommand(deptNameQuery, conn);
                deptNameCmd.Parameters.AddWithValue("@DeptId", departmentId);
                var departmentName = (await deptNameCmd.ExecuteScalarAsync())?.ToString() ?? "Unknown";

                string syncLicenseQuery = "UPDATE licenses SET department = @DeptName, department_id = @DeptId WHERE assigned_to = @Username";
                using var syncCmd = new MySqlCommand(syncLicenseQuery, conn);
                syncCmd.Parameters.AddWithValue("@DeptName", departmentName);
                syncCmd.Parameters.AddWithValue("@DeptId", departmentId);
                syncCmd.Parameters.AddWithValue("@Username", username);
                await syncCmd.ExecuteNonQueryAsync();

                // 2. Real-time broadcast to the user
                await _hubContext.Clients.Group($"user_{username.ToLower()}").SendAsync("UserUpdated", new
                {
                    Username = username,
                    Role = role,
                    DepartmentId = departmentId,
                    DepartmentName = departmentName,
                    AccountType = accountType
                });

                // 3. Signal admins to refresh their data
                await _hubContext.Clients.All.SendAsync("AdminDataRefreshed");
            }

            return success;
        }

        public async Task<LicenseAppeal?> GetLatestAppealAsync(string username)
        {
            using var conn = new MySqlConnection(connStr);
            await conn.OpenAsync();

            string query = "SELECT * FROM license_appeals WHERE username = @User ORDER BY id DESC LIMIT 1";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@User", username);

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new LicenseAppeal
                {
                    Id = Convert.ToInt32(reader["id"]),
                    Username = reader["username"]?.ToString() ?? string.Empty,
                    LicenseKey = reader["license_key"]?.ToString() ?? string.Empty,
                    Reason = reader["reason"]?.ToString() ?? string.Empty,
                    Status = reader["status"]?.ToString() ?? "Pending",
                    AdminNotes = reader["admin_notes"]?.ToString(),
                    AccountType = reader["account_type"]?.ToString(),
                    CreatedAt = Convert.ToDateTime(reader["created_at"]),
                    UpdatedAt = Convert.ToDateTime(reader["updated_at"])
                };
            }
            return null;
        }

        public async Task EmergencySeedAsync()
        {
            try
            {
                Console.WriteLine("[EMERGENCY-SEED] Starting...");
                using var conn = new MySqlConnection(connStr);
                await conn.OpenAsync();

                // 1. Ensure tables exist
                await EnsureTablesExistAsync(conn);

                // Run One-time Safe Reconstruction
                await ReconstructDepartmentRegistryAsync(conn);

                // 5. Cleanup existing root data (Order matters for FK)
                string masterKey = "FMESD-MASTER-ROOT-2026-X";
                string rootUser = "FMESD_Root";
                string rootDeptId = "SYSTEM-9999"; 
                string rootDeptName = "Global Systems Administration";

                Console.WriteLine("[EMERGENCY-SEED] Cleaning up dependent data...");
                
                // Delete appeals
                Console.WriteLine("[EMERGENCY-SEED] Deleting appeals...");
                await ExecuteRawAsync(conn, "DELETE FROM license_appeals WHERE username = @u", new Dictionary<string, object> {{"@u", rootUser}});
                
                // Delete user notifications
                Console.WriteLine("[EMERGENCY-SEED] Deleting notifications...");
                try { await ExecuteRawAsync(conn, "DELETE FROM user_notifications WHERE username = @u", new Dictionary<string, object> {{"@u", rootUser}}); } catch {}

                // Delete machine registrations
                Console.WriteLine("[EMERGENCY-SEED] Deleting machine registrations...");
                await ExecuteRawAsync(conn, "DELETE FROM machine_registrations WHERE department_id = @d", new Dictionary<string, object> {{"@d", rootDeptId}});

                // Delete user
                Console.WriteLine("[EMERGENCY-SEED] Deleting root user...");
                await ExecuteRawAsync(conn, "DELETE FROM clients WHERE username = @u", new Dictionary<string, object> {{"@u", rootUser}});

                // Delete license
                Console.WriteLine("[EMERGENCY-SEED] Deleting master license...");
                await ExecuteRawAsync(conn, "DELETE FROM licenses WHERE license_key = @k", new Dictionary<string, object> {{"@k", masterKey}});

                // Delete department
                Console.WriteLine("[EMERGENCY-SEED] Deleting special department...");
                await ExecuteRawAsync(conn, "DELETE FROM departments WHERE DepartmentId = @d", new Dictionary<string, object> {{"@d", rootDeptId}});

                Console.WriteLine("[EMERGENCY-SEED] Inserting root data...");

                // Insert department
                Console.WriteLine("[EMERGENCY-SEED] Inserting department...");
                await ExecuteRawAsync(conn, "INSERT INTO departments (DepartmentId, DepartmentName, Category) VALUES (@d, @n, 'System')", 
                    new Dictionary<string, object> {{"@d", rootDeptId}, {"@n", rootDeptName}});
                
                // Verify department was inserted
                var verifyCmd = new MySqlCommand("SELECT COUNT(*) FROM departments WHERE DepartmentId = @d", conn);
                verifyCmd.Parameters.AddWithValue("@d", rootDeptId);
                var count = Convert.ToInt32(await verifyCmd.ExecuteScalarAsync());
                Console.WriteLine($"[EMERGENCY-SEED] Department verification: {count} row(s) found");
                if (count == 0)
                {
                    throw new Exception("Failed to insert department SYSTEM-9999");
                }

                // Insert license
                await ExecuteRawAsync(conn, @"INSERT INTO licenses 
                    (license_key, assigned_to, department, department_id, expiry_date, license_type, is_active) 
                    VALUES (@k, 'Root System', @dn, @di, '2099-12-31', 'System Master', 1)", 
                    new Dictionary<string, object> {{"@k", masterKey}, {"@dn", rootDeptName}, {"@di", rootDeptId}});

                // Insert user
                await ExecuteRawAsync(conn, @"INSERT INTO clients 
                    (username, password, DepartmentId, role, account_type, is_active) 
                    VALUES (@u, @p, @di, 'Super', 'Root Special', 1)", 
                    new Dictionary<string, object> {{"@u", rootUser}, {"@p", "SuperAdmin123!"}, {"@di", rootDeptId}});

                Console.WriteLine("[EMERGENCY-SEED] Finished successfully.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[EMERGENCY-SEED] ERROR: {ex.Message}");
                Console.WriteLine(ex.StackTrace);
                throw;
            }
        }

        public static async Task EnsureTablesExistAsync(MySqlConnection conn)
        {
            string[] queries = {
                @"CREATE TABLE IF NOT EXISTS departments (
                    DepartmentId VARCHAR(255) PRIMARY KEY,
                    DepartmentName VARCHAR(255) NOT NULL,
                    Category VARCHAR(255) NULL
                )",
                @"CREATE TABLE IF NOT EXISTS licenses (
                    license_key VARCHAR(255) PRIMARY KEY,
                    assigned_to VARCHAR(255),
                    department VARCHAR(255),
                    department_id VARCHAR(255),
                    issue_date DATETIME DEFAULT CURRENT_TIMESTAMP,
                    expiry_date DATETIME,
                    hwid VARCHAR(255),
                    is_active TINYINT(1) DEFAULT 1,
                    license_type VARCHAR(50) DEFAULT 'Individual',
                    email VARCHAR(255)
                )",
                @"CREATE TABLE IF NOT EXISTS clients (
                    username VARCHAR(255) PRIMARY KEY,
                    password VARCHAR(255) NOT NULL,
                    email VARCHAR(255),
                    DepartmentId VARCHAR(255),
                    role VARCHAR(50) DEFAULT 'Manager',
                    account_type VARCHAR(50) DEFAULT 'Individual',
                    is_active TINYINT(1) DEFAULT 1,
                    expiry_date DATETIME,
                    license_key VARCHAR(255),
                    last_hwid VARCHAR(255),
                    dark_mode TINYINT(1) DEFAULT 0,
                    accent_color VARCHAR(7) DEFAULT '#1e40af',
                    selected_font VARCHAR(100) DEFAULT 'Outfit',
                    sidebar_collapsed TINYINT(1) DEFAULT 0,
                    notif_upcoming TINYINT(1) DEFAULT 1,
                    notif_halfway TINYINT(1) DEFAULT 1,
                    notif_ending TINYINT(1) DEFAULT 1,
                    notif_finished TINYINT(1) DEFAULT 1
                )",
                @"CREATE TABLE IF NOT EXISTS jobs (
                    Id INT AUTO_INCREMENT PRIMARY KEY,
                    Title VARCHAR(512),
                    Description VARCHAR(512),
                    StartDate DATETIME NOT NULL,
                    EndDate DATETIME NOT NULL,
                    IssueDate DATETIME DEFAULT CURRENT_TIMESTAMP,
                    BackColorHex VARCHAR(512),
                    Status VARCHAR(512),
                    DepartmentId VARCHAR(255) NOT NULL,
                    FOREIGN KEY (DepartmentId) REFERENCES departments(DepartmentId) ON DELETE CASCADE
                )",
                @"CREATE TABLE IF NOT EXISTS MachineRegistrations (
                    Id INT AUTO_INCREMENT PRIMARY KEY,
                    HWID VARCHAR(255) NOT NULL,
                    DepartmentId VARCHAR(255) NOT NULL,
                    DepartmentName VARCHAR(255) NOT NULL,
                    RegisteredAt DATETIME NOT NULL,
                    LastUsedAt DATETIME NOT NULL,
                    RegisteredBy VARCHAR(255) NULL,
                    ResetCount INT DEFAULT 0,
                    LastResetAt DATETIME NULL,
                    LastResetBy VARCHAR(255) NULL,
                    IsActive BOOLEAN DEFAULT TRUE,
                    Notes TEXT NULL,
                    INDEX idx_hwid (HWID),
                    INDEX idx_department_reg (DepartmentId),
                    INDEX idx_active_reg (IsActive)
                )",
                @"CREATE TABLE IF NOT EXISTS WorkstationRequests (
                    Id INT AUTO_INCREMENT PRIMARY KEY,
                    HWID VARCHAR(255) NOT NULL,
                    Username VARCHAR(255) NOT NULL,
                    DepartmentName VARCHAR(255) NOT NULL,
                    Reason TEXT NOT NULL,
                    Status VARCHAR(50) DEFAULT 'Pending',
                    CreatedAt DATETIME DEFAULT CURRENT_TIMESTAMP,
                    AdminNotes TEXT NULL,
                    ResolvedBy VARCHAR(255) NULL,
                    INDEX idx_req_hwid (HWID),
                    INDEX idx_req_status (Status)
                )",
                @"CREATE TABLE IF NOT EXISTS AuditLogs (
                    Id INT AUTO_INCREMENT PRIMARY KEY,
                    Action VARCHAR(255) NOT NULL,
                    PerformedBy VARCHAR(255) NOT NULL,
                    Target VARCHAR(255) NULL,
                    Details TEXT NULL,
                    Timestamp DATETIME NOT NULL,
                    INDEX idx_action (Action),
                    INDEX idx_performer (PerformedBy),
                    INDEX idx_timestamp (Timestamp)
                )",
                @"CREATE TABLE IF NOT EXISTS license_appeals (
                    id INT AUTO_INCREMENT PRIMARY KEY,
                    username VARCHAR(255) NOT NULL,
                    license_key VARCHAR(255) NOT NULL,
                    reason TEXT NOT NULL,
                    status VARCHAR(50) DEFAULT 'Pending',
                    account_type VARCHAR(50),
                    admin_notes TEXT,
                    created_at DATETIME DEFAULT CURRENT_TIMESTAMP,
                    updated_at DATETIME DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP
                )"
            };

            foreach (var q in queries)
            {
                using var cmd = new MySqlCommand(q, conn);
                await cmd.ExecuteNonQueryAsync();
            }

            // Ensure Category column exists if table already existed without it
            try
            {
                string addCol = "ALTER TABLE departments ADD COLUMN Category VARCHAR(255) NULL";
                using var colCmd = new MySqlCommand(addCol, conn);
                await colCmd.ExecuteNonQueryAsync();
            }
            catch { /* Column exists */ }

            // Ensure expiry_date column exists in clients
            try
            {
                string addExpiry = "ALTER TABLE clients ADD COLUMN expiry_date DATETIME NULL";
                using var expCmd = new MySqlCommand(addExpiry, conn);
                await expCmd.ExecuteNonQueryAsync();
            }
            catch { /* Column exists */ }

            // Ensure license_key column exists in clients (for compatibility/history)
            try
            {
                string addKey = "ALTER TABLE clients ADD COLUMN license_key VARCHAR(255) NULL";
                using var keyCmd = new MySqlCommand(addKey, conn);
                await keyCmd.ExecuteNonQueryAsync();
            }
            catch { /* Column exists */ }

            await MigrateLicenseDataToUsersAsync(conn);
        }

        public static async Task MigrateLicenseDataToUsersAsync(MySqlConnection conn)
        {
            Console.WriteLine("[DB-MIGRATE] Migrating license data to user accounts...");
            // Port expiry_date and last_hwid from licenses to clients where assigned_to matches username
            string migrateQuery = @"
                UPDATE clients c
                JOIN licenses l ON c.username = l.assigned_to
                SET c.expiry_date = l.expiry_date,
                    c.last_hwid = l.hwid,
                    c.license_key = l.license_key
                WHERE c.expiry_date IS NULL OR c.last_hwid IS NULL";
            
            using var cmd = new MySqlCommand(migrateQuery, conn);
            int rows = await cmd.ExecuteNonQueryAsync();
            Console.WriteLine($"[DB-MIGRATE] Ported data for {rows} users.");
        }

        public static async Task ReconstructDepartmentRegistryAsync(MySqlConnection conn)
        {
            Console.WriteLine("[DB-RECONSTRUCT] Starting safe department reconstruction...");
            using (var fkCmd = new MySqlCommand("SET FOREIGN_KEY_CHECKS = 0", conn))
                await fkCmd.ExecuteNonQueryAsync();

            try
            {
                using (var dropCmd = new MySqlCommand("DROP TABLE IF EXISTS departments", conn))
                    await dropCmd.ExecuteNonQueryAsync();

                await EnsureTablesExistAsync(conn);
                await SeedDepartmentsAsync(conn);
                await MigrateDepartmentIdsAsync(conn);
                
                Console.WriteLine("[DB-RECONSTRUCT] Registry rebuilt and migrated successfully.");
            }
            finally
            {
                using (var fkCmd = new MySqlCommand("SET FOREIGN_KEY_CHECKS = 1", conn))
                    await fkCmd.ExecuteNonQueryAsync();
            }
        }

        private static async Task MigrateDepartmentIdsAsync(MySqlConnection conn)
        {
            var mapping = new Dictionary<string, string>
            {
                // Legacy to Standard (2100 series)
                { "FMESD", "FMESD-2101" }, { "2101", "FMESD-2101" }, { "FMESD-4003", "FMESD-2101" },
                { "Property", "ASSET-2102" }, { "2102", "ASSET-2102" }, { "ASSET-5005", "ASSET-2102" },
                { "MIS", "MIS-2103" }, { "2103", "MIS-2103" }, { "MIS-4005", "MIS-2103" },
                { "Admin", "ADMIT-2104" }, { "2104", "ADMIT-2104" }, { "ADMIT-4001", "ADMIT-2104" },
                { "OR", "OR-2105" }, { "2105", "OR-2105" }, { "OR-3106", "OR-2105" },
                { "NICU", "NICU-2106" }, { "2106", "NICU-2106" }, { "NICU-3105", "NICU-2106" },
                { "Medical Records", "HIMD-2107" }, { "2107", "HIMD-2107" }, { "HIMD-4103", "HIMD-2107" },
                { "Nurse Station", "NURSE-2108" }, { "2108", "NURSE-2108" }, { "NURSE-3101", "NURSE-2108" },
                { "Global", "GLOBAL-0001" }, { "GLOBAL-0001", "GLOBAL-0001" },
                { "GLOBAL_SYS_ADMIN", "SYSTEM-9999" }, { "SYSTEM-9999", "SYSTEM-9999" }
            };

            string[] tables = { "jobs", "licenses", "clients", "wards", "medical_assets", "inventory_items", "machine_registrations", "license_appeals" };

            foreach (var map in mapping)
            {
                // Skip if old == new to avoid unnecessary updates
                if (map.Key == map.Value) continue;
                // Update departments table first (if exists with old ID)
                string updateDept = "UPDATE departments SET DepartmentId = @New WHERE DepartmentId = @Old";
                using (var cmd = new MySqlCommand(updateDept, conn))
                {
                    cmd.Parameters.AddWithValue("@Old", map.Key);
                    cmd.Parameters.AddWithValue("@New", map.Value);
                    try { await cmd.ExecuteNonQueryAsync(); } catch { /* Likely entry with map.Value already exists */ }
                }

                foreach (var table in tables)
                {
                    string colName = (table == "jobs") ? "DepartmentId" : (table == "licenses" ? "department_id" : "DepartmentId");
                    if (table == "licenses")
                    {
                        // Licenses also has 'department' (name) which we should update if needed, but ID is key
                        string updateLic = "UPDATE licenses SET department_id = @New WHERE department_id = @Old";
                        using var cmd = new MySqlCommand(updateLic, conn);
                        cmd.Parameters.AddWithValue("@Old", map.Key);
                        cmd.Parameters.AddWithValue("@New", map.Value);
                        try { await cmd.ExecuteNonQueryAsync(); } catch {}
                    }
                    else if (table == "machine_registrations")
                    {
                        string updateMach = "UPDATE machine_registrations SET department_id = @New WHERE department_id = @Old";
                        using var cmd = new MySqlCommand(updateMach, conn);
                        cmd.Parameters.AddWithValue("@Old", map.Key);
                        cmd.Parameters.AddWithValue("@New", map.Value);
                        try { await cmd.ExecuteNonQueryAsync(); } catch {}
                    }
                    else
                    {
                        string updateTable = $"UPDATE {table} SET DepartmentId = @New WHERE DepartmentId = @Old";
                        using var cmd = new MySqlCommand(updateTable, conn);
                        cmd.Parameters.AddWithValue("@Old", map.Key);
                        cmd.Parameters.AddWithValue("@New", map.Value);
                        try { await cmd.ExecuteNonQueryAsync(); } catch {}
                    }
                    
                    // Special case for jobs RequestedByDeptId
                    if (table == "jobs")
                    {
                        string updateReq = "UPDATE jobs SET RequestedByDeptId = @New WHERE RequestedByDeptId = @Old";
                        using var cmd = new MySqlCommand(updateReq, conn);
                        cmd.Parameters.AddWithValue("@Old", map.Key);
                        cmd.Parameters.AddWithValue("@New", map.Value);
                        try { await cmd.ExecuteNonQueryAsync(); } catch {}
                    }
                }
            }
        }

        private static async Task SeedDepartmentsAsync(MySqlConnection conn)
        {
            var depts = new List<(string Id, string Name, string Cat)>
            {
                // Management & Executive (1000s)
                ("BOARD-1001", "Board of Directors", "Management"),
                ("PRES-1002", "President", "Management"),
                ("LEGAL-1003", "Legal Counsel", "Management"),
                ("AUDIT-1004", "External Auditor", "Management"),
                ("SEC-1005", "Executive Secretary", "Management"),
                
                // Quality & Compliance (2200s)
                ("QMDO-2201", "Quality Management Division Office", "Quality & Compliance"),
                ("QMS-2202", "Quality Management System", "Quality & Compliance"),
                ("EMS-2203", "Environmental Management System", "Quality & Compliance"),
                ("OHS-2204", "Occupational Health & Safety Management System", "Quality & Compliance"),
                ("HRD-2205", "Human Resource Management and Development", "Quality & Compliance"),
                ("SAFETY-2206", "Patient Safety Committee", "Quality & Compliance"),
                
                // Health Specialized Services (2300s)
                ("AMB-2301", "Ambulance", "Health Specialized Services"),
                ("DENTAL-2302", "Dental Care", "Health Specialized Services"),
                ("ENDO-2303", "Endoscopy", "Health Specialized Services"),
                ("FACIAL-2304", "Facial Care", "Health Specialized Services"),
                ("HEART-2305", "Heart Station", "Health Specialized Services"),
                ("HEMO-2306", "Hemodialysis", "Health Specialized Services"),
                ("HOME-2307", "Homecare", "Health Specialized Services"),
                ("LAB-2308", "Laboratory", "Health Specialized Services"),
                ("PHARM-2309", "Pharmacy", "Health Specialized Services"),
                ("REHAB-2310", "Physical Rehabilitation", "Health Specialized Services"),
                ("RAD-2311", "Radiology", "Health Specialized Services"),
                ("PULM-2312", "Pulmonary", "Health Specialized Services"),
                
                // Medical Services (2400s)
                ("MED-2401", "Internal Medicine", "Medical Services"),
                ("OBGYNE-2402", "OB-GYNE", "Medical Services"),
                ("PEDI-2403", "Pediatrics", "Medical Services"),
                ("SURG-2404", "Surgery", "Medical Services"),
                ("ANES-2405", "Anesthesiology", "Medical Services"),
                ("ENT-2406", "Ear, Nose, Throat", "Medical Services"),
                ("OPD-2407", "Outpatient Department", "Medical Services"),
                ("PATH-2408", "Pathology", "Medical Services"),
                
                // Nursing (2100s/2400s merged)
                ("NURSE-2108", "Nursing Service", "Nursing"),
                ("ER-2411", "Emergency Room", "Nursing"),
                ("WARD-2412", "General Wards", "Nursing"),
                ("ICU-2413", "Intensive Care Unit", "Nursing"),
                ("NICU-2106", "Neonatal Care Unit", "Nursing"),
                ("OR-2105", "OR Complex", "Nursing"),
                
                // Administrative & General Support (2100s)
                ("ADMIT-2104", "Admitting", "General Support Services"),
                ("CSSD-2111", "Central Sterilization Supply Department", "General Support Services"),
                ("FMESD-2101", "Facilities Management & Engineering Services", "General Support Services"),
                ("LINEN-2112", "Linen", "General Support Services"),
                ("MIS-2103", "Management Information System", "General Support Services"),
                ("MSS-2113", "Medical Social Service", "General Support Services"),
                
                // Auxiliary & Support (2100s/2500s)
                ("CAFE-2114", "Cafeteria", "Auxiliary Services"),
                ("DIET-2115", "Dietary", "Auxiliary Services"),
                ("HIMD-2107", "Health Information Management Dept", "Auxiliary Services"),
                ("HK-2501", "Housekeeping", "Out-sourced Services"),
                ("SECURITY-2502", "Security", "Out-sourced Services"),
                
                // Finance & External (2500s)
                ("ACCT-2503", "Accounting", "Finance Services"),
                ("BILL-2504", "Billing", "Finance Services"),
                ("CASH-2505", "Cashiering", "Finance Services"),
                ("PURCH-2506", "Purchasing", "Finance Services"),
                ("ASSET-2102", "Asset Management", "Finance Services"),
                ("MKT-2507", "Marketing", "External Affairs"),
                ("CS-2508", "Customer Service", "External Affairs")
            };

            foreach (var dept in depts)
            {
                string checkQuery = "SELECT Category FROM departments WHERE DepartmentId = @Id";
                using (var checkCmd = new MySqlCommand(checkQuery, conn))
                {
                    checkCmd.Parameters.AddWithValue("@Id", dept.Id);
                    var result = await checkCmd.ExecuteScalarAsync();
                    
                    if (result == null)
                    {
                        string insertQuery = "INSERT INTO departments (DepartmentId, DepartmentName, Category) VALUES (@Id, @Name, @Cat)";
                        using (var insertCmd = new MySqlCommand(insertQuery, conn))
                        {
                            insertCmd.Parameters.AddWithValue("@Id", dept.Id);
                            insertCmd.Parameters.AddWithValue("@Name", dept.Name);
                            insertCmd.Parameters.AddWithValue("@Cat", dept.Cat);
                            await insertCmd.ExecuteNonQueryAsync();
                        }
                    }
                    else if (result == DBNull.Value || string.IsNullOrEmpty(result.ToString()) || result.ToString() != dept.Cat || result.ToString() == "Uncategorized")
                    {
                        // Update category if missing, generic, or changed
                        string updateQuery = "UPDATE departments SET Category = @Cat, DepartmentName = @Name WHERE DepartmentId = @Id";
                        using (var updateCmd = new MySqlCommand(updateQuery, conn))
                        {
                            updateCmd.Parameters.AddWithValue("@Id", dept.Id);
                            updateCmd.Parameters.AddWithValue("@Name", dept.Name);
                            updateCmd.Parameters.AddWithValue("@Cat", dept.Cat);
                            await updateCmd.ExecuteNonQueryAsync();
                        }
                    }
                }
            }
        }

        private async Task ExecuteRawAsync(MySqlConnection conn, string query, Dictionary<string, object> parameters)
        {
            using var cmd = new MySqlCommand(query, conn);
            foreach (var p in parameters)
            {
                cmd.Parameters.AddWithValue(p.Key, p.Value);
            }
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task<List<AuditLog>> GetGlobalAuditLogsAsync()
        {
            return await _auditLog.GetGlobalAuditLogsAsync();
        }

        public async Task LogAuditActionAsync(string action, string performer, string target, string details)
        {
            await _auditLog.LogActionAsync(action, performer, target, details);
        }
    }
}
