using MySql.Data.MySqlClient;
using LicenseApi.Models;
using Microsoft.AspNetCore.SignalR;

namespace LicenseApi.Services
{
    public class LicenseService
    {
        private readonly string connStr;
        private readonly IHubContext<Hubs.NotificationHub> _hubContext;

        public LicenseService(IConfiguration configuration, IHubContext<Hubs.NotificationHub> hubContext)
        {
            connStr = configuration.GetConnectionString("DefaultConnection") 
                ?? "server=localhost;userid=root;password=;database=timetable_system";
            _hubContext = hubContext;
        }

        public string GetConnectionString()
        {
            return connStr;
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
                JOIN clients c ON l.department_id = c.DepartmentId
                WHERE c.username = @Username 
                AND (
                    (c.account_type = 'Individual' AND (LOWER(l.assigned_to) = LOWER(@Username) OR l.assigned_to = c.username OR @Username LIKE CONCAT('%', l.assigned_to, '%') OR l.assigned_to LIKE CONCAT('%', @Username, '%')))
                    OR 
                    ((c.account_type = 'Department' OR c.account_type = 'Corporate') AND (l.license_type = 'Department' OR l.license_type = 'Corporate'))
                )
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
                SELECT c.username, c.DepartmentId, d.DepartmentName, c.role, c.account_type, c.last_hwid
                FROM clients c
                JOIN departments d ON c.DepartmentId = d.DepartmentId
                WHERE c.username = @Username AND c.password = @Password";

            var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Username", username);
            cmd.Parameters.AddWithValue("@Password", password);

            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                return new User
                {
                    Username = reader["username"]?.ToString() ?? string.Empty,
                    DepartmentId = reader["DepartmentId"]?.ToString() ?? string.Empty,
                    DepartmentName = reader["DepartmentName"]?.ToString() ?? string.Empty,
                    Role = reader["role"]?.ToString() ?? "Manager",
                    AccountType = reader["account_type"]?.ToString() ?? "Individual",
                    LastHwid = reader["last_hwid"]?.ToString() ?? string.Empty
                };
            }
            return null;
        }

        public bool CreateUser(string username, string password, string licenseKey)
        {
            var license = GetLicenseByKey(licenseKey);
            if (license == null) throw new Exception("Invalid license key.");
            if (!license.IsActive) throw new Exception("License key is inactive.");
            if (license.ExpiryDate < DateTime.UtcNow) throw new Exception("License key is expired.");

            using var conn = new MySqlConnection(connStr);
            conn.Open();

            var cmd = new MySqlCommand("INSERT INTO clients (username, password, DepartmentId, role, account_type) VALUES (@Username, @Password, @DeptId, 'Manager', @AccountType)", conn);
            cmd.Parameters.AddWithValue("@Username", username);
            cmd.Parameters.AddWithValue("@Password", password);
            cmd.Parameters.AddWithValue("@DeptId", license.DepartmentId);
            cmd.Parameters.AddWithValue("@AccountType", license.LicenseType);

            bool success = cmd.ExecuteNonQuery() > 0;
            if (success)
            {
                // Sync license assigned_to to the actual username
                string syncQuery = "UPDATE licenses SET assigned_to = @Username WHERE license_key = @Key";
                using var syncCmd = new MySqlCommand(syncQuery, conn);
                syncCmd.Parameters.AddWithValue("@Username", username);
                syncCmd.Parameters.AddWithValue("@Key", licenseKey);
                syncCmd.ExecuteNonQuery();
            }
            return success;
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
            string query1 = "UPDATE licenses SET license_type = 'Department' WHERE license_type = 'Corporate'";
            using var cmd1 = new MySqlCommand(query1, conn);
            totalUpdated += await cmd1.ExecuteNonQueryAsync();
            
            // Update clients table
            string query2 = "UPDATE clients SET account_type = 'Department' WHERE account_type = 'Corporate'";
            using var cmd2 = new MySqlCommand(query2, conn);
            totalUpdated += await cmd2.ExecuteNonQueryAsync();
            
            return totalUpdated;
        }

        public async Task<List<User>> GetAllUsersAsync()
        {
            var users = new List<User>();
            using var conn = new MySqlConnection(connStr);
            await conn.OpenAsync();

            var query = @"
                SELECT c.username, c.DepartmentId, d.DepartmentName, c.role, c.account_type, c.last_hwid
                FROM clients c
                JOIN departments d ON c.DepartmentId = d.DepartmentId";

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
                    LastHwid = reader["last_hwid"]?.ToString() ?? string.Empty
                });
            }
            return users;
        }

        public async Task<bool> UpdateUserAsync(string username, string accountType, string departmentId, string role)
        {
            using var conn = new MySqlConnection(connStr);
            await conn.OpenAsync();

            string query = "UPDATE clients SET account_type = @AccountType, DepartmentId = @DeptId, role = @Role WHERE username = @Username";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Username", username);
            cmd.Parameters.AddWithValue("@AccountType", accountType);
            cmd.Parameters.AddWithValue("@DeptId", departmentId);
            cmd.Parameters.AddWithValue("@Role", role);

            return await cmd.ExecuteNonQueryAsync() > 0;
        }
    }
}