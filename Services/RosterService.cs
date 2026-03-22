using MySql.Data.MySqlClient;
using LicenseApi.Models;
using Microsoft.AspNetCore.SignalR;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace LicenseApi.Services
{
    public class RosterService
    {
        private readonly string _connectionString;
        private readonly IHubContext<Hubs.NotificationHub> _hubContext;

        public RosterService(IConfiguration configuration, IHubContext<Hubs.NotificationHub> hubContext)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") 
                ?? "server=localhost;userid=root;password=;database=timetable_system";
            _hubContext = hubContext;
        }

        public async Task RunRosterMigrationAsync()
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string createStaffTable = @"
                CREATE TABLE IF NOT EXISTS staff (
                    Id INT AUTO_INCREMENT PRIMARY KEY,
                    Name VARCHAR(255) NOT NULL,
                    Role VARCHAR(100) NOT NULL,
                    DepartmentId VARCHAR(255) NOT NULL,
                    Contact VARCHAR(255),
                    Status VARCHAR(50) DEFAULT 'Active'
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            string createRosterTable = @"
                CREATE TABLE IF NOT EXISTS roster_entries (
                    Id INT AUTO_INCREMENT PRIMARY KEY,
                    StaffId INT NOT NULL,
                    ShiftDate DATE NOT NULL,
                    ShiftType VARCHAR(50) NOT NULL,
                    Notes TEXT,
                    FOREIGN KEY (StaffId) REFERENCES staff(Id) ON DELETE CASCADE
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            using (var cmd = new MySqlCommand(createStaffTable, conn))
                await cmd.ExecuteNonQueryAsync();

            using (var cmd = new MySqlCommand(createRosterTable, conn))
                await cmd.ExecuteNonQueryAsync();
        }

        public async Task<List<StaffMember>> GetStaffAsync(string departmentId)
        {
            await RunRosterMigrationAsync();
            var staff = new List<StaffMember>();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = "SELECT * FROM staff WHERE DepartmentId = @DeptId";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@DeptId", departmentId);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                staff.Add(new StaffMember
                {
                    Id = Convert.ToInt32(reader["Id"]),
                    Name = reader["Name"].ToString()!,
                    Role = reader["Role"].ToString()!,
                    DepartmentId = reader["DepartmentId"].ToString()!,
                    Contact = reader["Contact"]?.ToString(),
                    Status = reader["Status"]?.ToString()
                });
            }
            return staff;
        }

        public async Task<bool> AddStaffAsync(StaffMember member)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = "INSERT INTO staff (Name, Role, DepartmentId, Contact, Status) VALUES (@Name, @Role, @DeptId, @Contact, @Status)";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Name", member.Name);
            cmd.Parameters.AddWithValue("@Role", member.Role);
            cmd.Parameters.AddWithValue("@DeptId", member.DepartmentId);
            cmd.Parameters.AddWithValue("@Contact", member.Contact ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@Status", member.Status ?? "Active");

            bool success = await cmd.ExecuteNonQueryAsync() > 0;
            if (success) await _hubContext.Clients.All.SendAsync("AdminDataRefreshed");
            return success;
        }

        public async Task<List<RosterEntry>> GetRosterAsync(string departmentId, DateTime startDate, DateTime endDate)
        {
            var entries = new List<RosterEntry>();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = @"
                SELECT r.*, s.Name as StaffName, s.Role 
                FROM roster_entries r
                JOIN staff s ON r.StaffId = s.Id
                WHERE s.DepartmentId = @DeptId AND r.ShiftDate BETWEEN @Start AND @End";
            
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@DeptId", departmentId);
            cmd.Parameters.AddWithValue("@Start", startDate.Date);
            cmd.Parameters.AddWithValue("@End", endDate.Date);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                entries.Add(new RosterEntry
                {
                    Id = Convert.ToInt32(reader["Id"]),
                    StaffId = Convert.ToInt32(reader["StaffId"]),
                    StaffName = reader["StaffName"].ToString()!,
                    Role = reader["Role"].ToString()!,
                    ShiftDate = Convert.ToDateTime(reader["ShiftDate"]),
                    ShiftType = reader["ShiftType"].ToString()!,
                    Notes = reader["Notes"]?.ToString()
                });
            }
            return entries;
        }

        public async Task<bool> AddRosterEntryAsync(RosterEntry entry)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = "INSERT INTO roster_entries (StaffId, ShiftDate, ShiftType, Notes) VALUES (@StaffId, @Date, @Shift, @Notes)";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@StaffId", entry.StaffId);
            cmd.Parameters.AddWithValue("@Date", entry.ShiftDate.Date);
            cmd.Parameters.AddWithValue("@Shift", entry.ShiftType);
            cmd.Parameters.AddWithValue("@Notes", entry.Notes ?? (object)DBNull.Value);

            bool success = await cmd.ExecuteNonQueryAsync() > 0;
            if (success) await _hubContext.Clients.Group(entry.StaffId.ToString()).SendAsync("JobsRefreshed"); // Re-use for UI sync
            return success;
        }
    }
}
