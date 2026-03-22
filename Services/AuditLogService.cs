using MySql.Data.MySqlClient;
using LicenseApi.Models;

namespace LicenseApi.Services
{
    public class AuditLogService
    {
        private readonly string _connectionString;

        public AuditLogService(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") 
                ?? "server=localhost;userid=root;password=;database=timetable_system";
        }

        public async Task LogActionAsync(string action, string performedBy, string? target = null, string? details = null)
        {
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                await connection.OpenAsync();

                var query = @"INSERT INTO AuditLogs (Action, PerformedBy, Target, Details, Timestamp) 
                              VALUES (@action, @by, @target, @details, @now)";

                using var cmd = new MySqlCommand(query, connection);
                cmd.Parameters.AddWithValue("@action", action);
                cmd.Parameters.AddWithValue("@by", performedBy);
                cmd.Parameters.AddWithValue("@target", (object?)target ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@details", (object?)details ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@now", DateTime.UtcNow);

                await cmd.ExecuteNonQueryAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AuditLog] Failed to log action: {ex.Message}");
            }
        }

        public async Task LogSlowQueryAsync(string querySnippet, long executionTimeMs, string? details = null)
        {
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                await connection.OpenAsync();

                var query = @"INSERT INTO AuditLogs (Action, PerformedBy, Target, Details, Timestamp) 
                              VALUES ('Optimization', 'System', @target, @details, @now)";

                using var cmd = new MySqlCommand(query, connection);
                cmd.Parameters.AddWithValue("@target", $"Slow Query: {executionTimeMs}ms");
                cmd.Parameters.AddWithValue("@details", $"Time: {executionTimeMs}ms\nQuery: {querySnippet}\n{details}");
                cmd.Parameters.AddWithValue("@now", DateTime.UtcNow);

                await cmd.ExecuteNonQueryAsync();
                Console.WriteLine($"[AuditLog] Slow query logged: {executionTimeMs}ms");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AuditLog] Failed to log slow query: {ex.Message}");
            }
        }

        public async Task<List<AuditLog>> GetGlobalAuditLogsAsync()
        {
            var logs = new List<AuditLog>();
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                await connection.OpenAsync();

                var query = "SELECT * FROM AuditLogs ORDER BY Timestamp DESC LIMIT 200";
                using var cmd = new MySqlCommand(query, connection);
                using var reader = await cmd.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    logs.Add(new AuditLog
                    {
                        Id = Convert.ToInt32(reader["Id"]),
                        Action = reader["Action"].ToString() ?? "",
                        PerformedBy = reader["PerformedBy"].ToString() ?? "",
                        Target = reader["Target"] == DBNull.Value ? null : reader["Target"].ToString(),
                        Details = reader["Details"] == DBNull.Value ? null : reader["Details"].ToString(),
                        Timestamp = DateTime.SpecifyKind(Convert.ToDateTime(reader["Timestamp"]), DateTimeKind.Utc)
                    });
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AuditLog] Failed to fetch logs: {ex.Message}");
            }
            return logs;
        }

        public async Task<List<AuditLog>> GetFilteredAuditLogsAsync(
            DateTime? startDate = null,
            DateTime? endDate = null,
            string? actionFilter = null,
            string? performerFilter = null,
            string? targetFilter = null,
            int page = 1,
            int pageSize = 50)
        {
            var logs = new List<AuditLog>();
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                await connection.OpenAsync();

                var conditions = new List<string>();
                var parameters = new List<MySqlParameter>();

                if (startDate.HasValue)
                {
                    conditions.Add("Timestamp >= @startDate");
                    parameters.Add(new MySqlParameter("@startDate", startDate.Value));
                }

                if (endDate.HasValue)
                {
                    conditions.Add("Timestamp <= @endDate");
                    parameters.Add(new MySqlParameter("@endDate", endDate.Value.AddDays(1).AddSeconds(-1)));
                }

                if (!string.IsNullOrWhiteSpace(actionFilter))
                {
                    conditions.Add("Action LIKE @action");
                    parameters.Add(new MySqlParameter("@action", $"%{actionFilter}%"));
                }

                if (!string.IsNullOrWhiteSpace(performerFilter))
                {
                    conditions.Add("PerformedBy LIKE @performer");
                    parameters.Add(new MySqlParameter("@performer", $"%{performerFilter}%"));
                }

                if (!string.IsNullOrWhiteSpace(targetFilter))
                {
                    conditions.Add("Target LIKE @target");
                    parameters.Add(new MySqlParameter("@target", $"%{targetFilter}%"));
                }

                var whereClause = conditions.Count > 0 ? "WHERE " + string.Join(" AND ", conditions) : "";
                var offset = (page - 1) * pageSize;

                var query = $@"SELECT * FROM AuditLogs 
                              {whereClause} 
                              ORDER BY Timestamp DESC 
                              LIMIT @limit OFFSET @offset";

                using var cmd = new MySqlCommand(query, connection);
                foreach (var param in parameters)
                {
                    cmd.Parameters.Add(param);
                }
                cmd.Parameters.AddWithValue("@limit", pageSize);
                cmd.Parameters.AddWithValue("@offset", offset);

                using var reader = await cmd.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    logs.Add(new AuditLog
                    {
                        Id = Convert.ToInt32(reader["Id"]),
                        Action = reader["Action"].ToString() ?? "",
                        PerformedBy = reader["PerformedBy"].ToString() ?? "",
                        Target = reader["Target"] == DBNull.Value ? null : reader["Target"].ToString(),
                        Details = reader["Details"] == DBNull.Value ? null : reader["Details"].ToString(),
                        Timestamp = DateTime.SpecifyKind(Convert.ToDateTime(reader["Timestamp"]), DateTimeKind.Utc)
                    });
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AuditLog] Failed to fetch filtered logs: {ex.Message}");
            }
            return logs;
        }

        public async Task<int> GetAuditLogCountAsync(
            DateTime? startDate = null,
            DateTime? endDate = null,
            string? actionFilter = null,
            string? performerFilter = null,
            string? targetFilter = null)
        {
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                await connection.OpenAsync();

                var conditions = new List<string>();
                var parameters = new List<MySqlParameter>();

                if (startDate.HasValue)
                {
                    conditions.Add("Timestamp >= @startDate");
                    parameters.Add(new MySqlParameter("@startDate", startDate.Value));
                }

                if (endDate.HasValue)
                {
                    conditions.Add("Timestamp <= @endDate");
                    parameters.Add(new MySqlParameter("@endDate", endDate.Value.AddDays(1).AddSeconds(-1)));
                }

                if (!string.IsNullOrWhiteSpace(actionFilter))
                {
                    conditions.Add("Action LIKE @action");
                    parameters.Add(new MySqlParameter("@action", $"%{actionFilter}%"));
                }

                if (!string.IsNullOrWhiteSpace(performerFilter))
                {
                    conditions.Add("PerformedBy LIKE @performer");
                    parameters.Add(new MySqlParameter("@performer", $"%{performerFilter}%"));
                }

                if (!string.IsNullOrWhiteSpace(targetFilter))
                {
                    conditions.Add("Target LIKE @target");
                    parameters.Add(new MySqlParameter("@target", $"%{targetFilter}%"));
                }

                var whereClause = conditions.Count > 0 ? "WHERE " + string.Join(" AND ", conditions) : "";
                var query = $"SELECT COUNT(*) FROM AuditLogs {whereClause}";

                using var cmd = new MySqlCommand(query, connection);
                foreach (var param in parameters)
                {
                    cmd.Parameters.Add(param);
                }

                var result = await cmd.ExecuteScalarAsync();
                return Convert.ToInt32(result);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AuditLog] Failed to get count: {ex.Message}");
                return 0;
            }
        }

        public string GenerateCSV(List<AuditLog> logs)
        {
            var csv = new System.Text.StringBuilder();
            csv.AppendLine("ID,Action,Performed By,Target,Details,Timestamp");

            foreach (var log in logs)
            {
                csv.AppendLine($"{log.Id},\"{EscapeCSV(log.Action)}\",\"{EscapeCSV(log.PerformedBy)}\",\"{EscapeCSV(log.Target ?? "N/A")}\",\"{EscapeCSV(log.Details ?? "")}\",\"{log.Timestamp:yyyy-MM-dd HH:mm:ss}\"");
            }

            return csv.ToString();
        }

        private string EscapeCSV(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            return value.Replace("\"", "\"\"");
        }

        public async Task EnsureTableExistsAsync()
        {
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                await connection.OpenAsync();

                var query = @"
                    CREATE TABLE IF NOT EXISTS AuditLogs (
                        Id INT AUTO_INCREMENT PRIMARY KEY,
                        Action VARCHAR(255) NOT NULL,
                        PerformedBy VARCHAR(255) NOT NULL,
                        Target VARCHAR(255) NULL,
                        Details TEXT NULL,
                        Timestamp DATETIME NOT NULL,
                        INDEX idx_action (Action),
                        INDEX idx_performer (PerformedBy),
                        INDEX idx_timestamp (Timestamp)
                    )";

                using var cmd = new MySqlCommand(query, connection);
                await cmd.ExecuteNonQueryAsync();
                Console.WriteLine("[AuditLog] AuditLogs table ensured.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AuditLog] Failed to create table: {ex.Message}");
            }
        }
    }
}
