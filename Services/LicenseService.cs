using MySql.Data.MySqlClient;
using LicenseApi.Models;

namespace LicenseApi.Services
{
    public class LicenseService
    {
        private readonly string connStr = "server=localhost;userid=root;password=;database=timetable_system";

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
        public void SaveLicenseToDB(string licenseKey, string username, string department, DateTime expiryDate)
        {
            using var conn = new MySqlConnection(connStr);
            conn.Open();

            // Look up department_id from the departments table
            string deptQuery = "SELECT DepartmentId FROM departments WHERE DepartmentName = @dept LIMIT 1";
            using var deptCmd = new MySqlCommand(deptQuery, conn);
            deptCmd.Parameters.AddWithValue("@dept", department);
            var departmentId = deptCmd.ExecuteScalar();

            if (departmentId == null)
                throw new Exception($"Department '{department}' not found.");

            string query = @"INSERT INTO licenses 
                     (license_key, assigned_to, department, department_id, expiry_date) 
                     VALUES (@key, @user, @dept, @deptId, @expiry)";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@key", licenseKey);
            cmd.Parameters.AddWithValue("@user", username);
            cmd.Parameters.AddWithValue("@dept", department); // keep for display
            cmd.Parameters.AddWithValue("@deptId", departmentId);
            cmd.Parameters.AddWithValue("@expiry", expiryDate);
            cmd.ExecuteNonQuery();
        }

        // Get all licenses
        public List<License> GetAllLicenses()
        {
            var licenses = new List<License>();
            using var conn = new MySqlConnection(connStr);
            conn.Open();

            // 1. Add the is_active column to your query
            string query = "SELECT license_key, assigned_to, department, issue_date, expiry_date, hwid, is_active, department_id FROM licenses";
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
                    IsActive = isActiveStatus, // Use the value from the database
                    DepartmentId = reader["department_id"] == DBNull.Value ? string.Empty : reader["department_id"].ToString()!
                });
            }
            return licenses;
        }

        public License? GetLicenseByKey(string licenseKey)
        {
            using var conn = new MySqlConnection(connStr);
            conn.Open();

            string query = @"SELECT license_key, assigned_to, department, issue_date, expiry_date, hwid, is_active, department_id 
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
                    DepartmentId = reader["department_id"] == DBNull.Value ? string.Empty : reader["department_id"].ToString()!
                };
            }
            return null;
        }


        public bool UpdateLicenseStatus(string licenseKey, bool isActive)
        {
            using var conn = new MySqlConnection(connStr);
            conn.Open();
            var query = "UPDATE licenses SET is_active=@active WHERE license_key=@key";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@active", isActive);
            cmd.Parameters.AddWithValue("@key", licenseKey);
            return cmd.ExecuteNonQuery() > 0;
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

            var cmd = new MySqlCommand("SELECT * FROM clients WHERE username = @Username AND password = @Password", conn);
            cmd.Parameters.AddWithValue("@Username", username);
            cmd.Parameters.AddWithValue("@Password", password);

            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                return new User
                {
                    Username = reader["username"].ToString()!,
                    DepartmentId = reader["DepartmentId"].ToString()!
                };
            }
            return null;
        }
    }
}