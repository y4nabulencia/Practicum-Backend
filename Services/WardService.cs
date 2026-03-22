using MySql.Data.MySqlClient;
using LicenseApi.Models;
using Microsoft.AspNetCore.SignalR;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace LicenseApi.Services
{
    public class WardService
    {
        private readonly string _connectionString;
        private readonly IHubContext<Hubs.NotificationHub> _hubContext;

        public WardService(IConfiguration configuration, IHubContext<Hubs.NotificationHub> hubContext)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") 
                ?? "server=localhost;userid=root;password=;database=timetable_system";
            _hubContext = hubContext;
        }

        public async Task RunWardMigrationAsync()
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string createWardsTable = @"
                CREATE TABLE IF NOT EXISTS wards (
                    Id INT AUTO_INCREMENT PRIMARY KEY,
                    Name VARCHAR(255) NOT NULL,
                    DepartmentId VARCHAR(255) NOT NULL,
                    TotalBeds INT DEFAULT 0,
                    Type VARCHAR(100) DEFAULT 'General'
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            string createBedsTable = @"
                CREATE TABLE IF NOT EXISTS beds (
                    Id INT AUTO_INCREMENT PRIMARY KEY,
                    WardId INT NOT NULL,
                    BedNumber VARCHAR(50) NOT NULL,
                    Status VARCHAR(50) DEFAULT 'Available',
                    PatientName VARCHAR(255),
                    PatientId VARCHAR(100),
                    AdmissionDate DATETIME,
                    Notes TEXT,
                    FOREIGN KEY (WardId) REFERENCES wards(Id) ON DELETE CASCADE
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            using (var cmd = new MySqlCommand(createWardsTable, conn))
                await cmd.ExecuteNonQueryAsync();

            using (var cmd = new MySqlCommand(createBedsTable, conn))
                await cmd.ExecuteNonQueryAsync();

            // Seed a default ward if none exists
            string checkWards = "SELECT COUNT(*) FROM wards";
            using (var cmd = new MySqlCommand(checkWards, conn))
            {
                var count = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                if (count == 0)
                {
                    string seedWard = "INSERT INTO wards (Name, DepartmentId, TotalBeds, Type) VALUES ('NICU Main', 'NICU-2106', 10, 'NICU'), ('Emergency Ward A', 'GLOBAL-0001', 8, 'General')";
                    using var seedCmd = new MySqlCommand(seedWard, conn);
                    await seedCmd.ExecuteNonQueryAsync();
                    
                    // Add 10 beds to NICU
                    for (int i = 1; i <= 10; i++)
                    {
                        string seedBed = "INSERT INTO beds (WardId, BedNumber, Status) VALUES (1, @num, 'Available')";
                        using var bedCmd = new MySqlCommand(seedBed, conn);
                        bedCmd.Parameters.AddWithValue("@num", "N-" + i);
                        await bedCmd.ExecuteNonQueryAsync();
                    }

                    // Add 8 beds to Global Emergency
                    for (int i = 1; i <= 8; i++)
                    {
                        string seedBed = "INSERT INTO beds (WardId, BedNumber, Status) VALUES (2, @num, 'Available')";
                        using var bedCmd = new MySqlCommand(seedBed, conn);
                        bedCmd.Parameters.AddWithValue("@num", "E-" + i);
                        await bedCmd.ExecuteNonQueryAsync();
                    }
                }
            }
        }

        public async Task<List<WardStatus>> GetAllWardsAsync(string departmentId)
        {
            await RunWardMigrationAsync();
            var results = new List<WardStatus>();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            // FMESD can see everything for maintenance. Others see their dept + Global.
            string wardQuery = (departmentId == "FMESD" || departmentId == "FMESD-2101" || departmentId == "Admin" || departmentId == "Root" || departmentId == "SYSTEM-9999")
                ? "SELECT * FROM wards"
                : "SELECT * FROM wards WHERE DepartmentId = @DeptId OR DepartmentId = 'GLOBAL-0001' OR DepartmentId = 'Global'";
            
            using var wardCmd = new MySqlCommand(wardQuery, conn);
            wardCmd.Parameters.AddWithValue("@DeptId", departmentId);

            using var reader = await wardCmd.ExecuteReaderAsync();
            var wards = new List<Ward>();
            while (await reader.ReadAsync())
            {
                wards.Add(new Ward
                {
                    Id = Convert.ToInt32(reader["Id"]),
                    Name = reader["Name"].ToString()!,
                    DepartmentId = reader["DepartmentId"].ToString()!,
                    TotalBeds = Convert.ToInt32(reader["TotalBeds"]),
                    Type = reader["Type"].ToString()!
                });
            }
            reader.Close();

            foreach (var ward in wards)
            {
                var status = new WardStatus { Ward = ward };
                string bedQuery = "SELECT * FROM beds WHERE WardId = @WardId";
                using var bedCmd = new MySqlCommand(bedQuery, conn);
                bedCmd.Parameters.AddWithValue("@WardId", ward.Id);
                
                using var bedReader = await bedCmd.ExecuteReaderAsync();
                while (await bedReader.ReadAsync())
                {
                    var bed = new Bed
                    {
                        Id = Convert.ToInt32(bedReader["Id"]),
                        WardId = ward.Id,
                        BedNumber = bedReader["BedNumber"].ToString()!,
                        Status = bedReader["Status"].ToString()!,
                        PatientName = bedReader["PatientName"]?.ToString(),
                        PatientId = bedReader["PatientId"]?.ToString(),
                        AdmissionDate = bedReader["AdmissionDate"] != DBNull.Value ? Convert.ToDateTime(bedReader["AdmissionDate"]) : null,
                        Notes = bedReader["Notes"]?.ToString()
                    };
                    status.Beds.Add(bed);
                    if (bed.Status == "Occupied") status.OccupiedCount++;
                    else if (bed.Status == "Available") status.AvailableCount++;
                }
                bedReader.Close();
                results.Add(status);
            }

            return results;
        }

        public async Task<bool> UpdateBedStatusAsync(int bedId, string status, string? patientName = null, string? patientId = null)
        {
            await RunWardMigrationAsync();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = @"
                UPDATE beds 
                SET Status = @Status, 
                    PatientName = @Name, 
                    PatientId = @PId, 
                    AdmissionDate = @Date
                WHERE Id = @Id";
            
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Id", bedId);
            cmd.Parameters.AddWithValue("@Status", status);
            cmd.Parameters.AddWithValue("@Name", (object?)patientName ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@PId", (object?)patientId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Date", status == "Occupied" ? DateTime.UtcNow : (object)DBNull.Value);

            bool success = await cmd.ExecuteNonQueryAsync() > 0;
            if (success) await _hubContext.Clients.All.SendAsync("AdminDataRefreshed");
            return success;
        }
    }
}
