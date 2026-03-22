using MySql.Data.MySqlClient;
using LicenseApi.Models;
using Microsoft.AspNetCore.SignalR;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace LicenseApi.Services
{
    public class EmergencyService
    {
        private readonly string _connectionString;
        private readonly IHubContext<Hubs.NotificationHub> _hubContext;

        public EmergencyService(IConfiguration configuration, IHubContext<Hubs.NotificationHub> hubContext)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") 
                ?? "server=localhost;userid=root;password=;database=timetable_system";
            _hubContext = hubContext;
        }

        public async Task RunEmergencyMigrationAsync()
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string createCodesTable = @"
                CREATE TABLE IF NOT EXISTS emergency_codes (
                    Id INT AUTO_INCREMENT PRIMARY KEY,
                    Name VARCHAR(100) NOT NULL,
                    ColorHex VARCHAR(10) NOT NULL,
                    Description TEXT,
                    AudioAlertUrl VARCHAR(255)
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            string createAlertsTable = @"
                CREATE TABLE IF NOT EXISTS active_alerts (
                    Id INT AUTO_INCREMENT PRIMARY KEY,
                    CodeId INT NOT NULL,
                    Location VARCHAR(255) NOT NULL,
                    TriggeredAt DATETIME NOT NULL,
                    TriggeredBy VARCHAR(255) NOT NULL,
                    IsDrill BOOLEAN DEFAULT FALSE,
                    IsActive BOOLEAN DEFAULT TRUE,
                    FOREIGN KEY (CodeId) REFERENCES emergency_codes(Id)
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            using (var cmd = new MySqlCommand(createCodesTable, conn))
                await cmd.ExecuteNonQueryAsync();

            using (var cmd = new MySqlCommand(createAlertsTable, conn))
                await cmd.ExecuteNonQueryAsync();

            // Seed Codes
            string checkCodes = "SELECT COUNT(*) FROM emergency_codes";
            using (var cmd = new MySqlCommand(checkCodes, conn))
            {
                var count = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                if (count == 0)
                {
                    string seedCodes = "INSERT INTO emergency_codes (Name, ColorHex, Description, AudioAlertUrl) VALUES " +
                        "('Code Blue', '#3b82f6', 'Medical Emergency - Resuscitation Required', 'code_blue.mp3'), " +
                        "('Code Red', '#ef4444', 'Fire Emergency - Evacuate Area', 'fire_alarm.mp3'), " +
                        "('Code Black', '#1e293b', 'Bomb Threat / Security Lockdown', 'security_alert.mp3'), " +
                        "('Code Pink', '#ec4899', 'Infant Abduction / Pediatric Emergency', 'pediatric_alert.mp3')";
                    using var seedCmd = new MySqlCommand(seedCodes, conn);
                    await seedCmd.ExecuteNonQueryAsync();
                }
            }
        }

        public async Task<List<EmergencyCode>> GetCodesAsync()
        {
            await RunEmergencyMigrationAsync();
            var codes = new List<EmergencyCode>();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = "SELECT * FROM emergency_codes";
            using var cmd = new MySqlCommand(query, conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                codes.Add(new EmergencyCode
                {
                    Id = Convert.ToInt32(reader["Id"]),
                    Name = reader["Name"].ToString()!,
                    ColorHex = reader["ColorHex"].ToString()!,
                    Description = reader["Description"].ToString()!,
                    AudioAlertUrl = reader["AudioAlertUrl"]?.ToString() ?? ""
                });
            }
            return codes;
        }

        public async Task<ActiveAlert?> GetCurrentActiveAlertAsync()
        {
            await RunEmergencyMigrationAsync();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = @"
                SELECT a.*, c.Name, c.ColorHex, c.Description, c.AudioAlertUrl 
                FROM active_alerts a
                JOIN emergency_codes c ON a.CodeId = c.Id
                WHERE a.IsActive = TRUE 
                ORDER BY a.TriggeredAt DESC LIMIT 1";

            using var cmd = new MySqlCommand(query, conn);
            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new ActiveAlert
                {
                    Id = Convert.ToInt32(reader["Id"]),
                    CodeId = Convert.ToInt32(reader["CodeId"]),
                    Location = reader["Location"].ToString()!,
                    TriggeredAt = Convert.ToDateTime(reader["TriggeredAt"]),
                    TriggeredBy = reader["TriggeredBy"].ToString()!,
                    IsDrill = Convert.ToBoolean(reader["IsDrill"]),
                    IsActive = true,
                    Code = new EmergencyCode
                    {
                        Id = Convert.ToInt32(reader["CodeId"]),
                        Name = reader["Name"].ToString()!,
                        ColorHex = reader["ColorHex"].ToString()!,
                        Description = reader["Description"].ToString()!,
                        AudioAlertUrl = reader["AudioAlertUrl"]?.ToString() ?? ""
                    }
                };
            }
            return null;
        }

        public async Task<bool> TriggerCodeAsync(int codeId, string location, string username, bool isDrill)
        {
            await RunEmergencyMigrationAsync();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            // Deactivate existing alerts first (only one active code at a time for simplicity)
            string deactivate = "UPDATE active_alerts SET IsActive = FALSE WHERE IsActive = TRUE";
            using (var dcmd = new MySqlCommand(deactivate, conn))
                await dcmd.ExecuteNonQueryAsync();

            string query = "INSERT INTO active_alerts (CodeId, Location, TriggeredAt, TriggeredBy, IsDrill, IsActive) " +
                           "VALUES (@CodeId, @Loc, @Time, @User, @Drill, TRUE)";
            
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@CodeId", codeId);
            cmd.Parameters.AddWithValue("@Loc", location);
            cmd.Parameters.AddWithValue("@Time", DateTime.UtcNow);
            cmd.Parameters.AddWithValue("@User", username);
            cmd.Parameters.AddWithValue("@Drill", isDrill);

            bool success = await cmd.ExecuteNonQueryAsync() > 0;
            if (success)
            {
                var alert = await GetCurrentActiveAlertAsync();
                await _hubContext.Clients.All.SendAsync("EmergencyAlertTriggered", alert);
            }
            return success;
        }

        public async Task<bool> ClearActiveAlertAsync()
        {
            await RunEmergencyMigrationAsync();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = "UPDATE active_alerts SET IsActive = FALSE WHERE IsActive = TRUE";
            using var cmd = new MySqlCommand(query, conn);
            bool success = await cmd.ExecuteNonQueryAsync() > 0;
            
            if (success)
                await _hubContext.Clients.All.SendAsync("EmergencyAlertCleared");
            
            return success;
        }
    }
}
