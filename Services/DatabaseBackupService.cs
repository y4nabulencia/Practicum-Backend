using MySql.Data.MySqlClient;
using System.Text;

namespace LicenseApi.Services
{
    public class DatabaseBackupService : IHostedService, IDisposable
    {
        private readonly string _connectionString;
        private readonly string _backupFolder;
        private Timer? _timer;
        private readonly ILogger<DatabaseBackupService> _logger;
        private readonly IServiceScopeFactory _scopeFactory;

        public DatabaseBackupService(IConfiguration configuration, ILogger<DatabaseBackupService> logger, IServiceScopeFactory scopeFactory)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") 
                ?? "server=localhost;userid=root;password=;database=timetable_system";
            _backupFolder = Path.Combine(Directory.GetCurrentDirectory(), "Backups");
            _logger = logger;
            _scopeFactory = scopeFactory;

            if (!Directory.Exists(_backupFolder))
            {
                Directory.CreateDirectory(_backupFolder);
            }
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Database Backup Service is starting.");

            // Schedule to run at 2 AM Philippines Time (UTC+8)
            var phTimeNow = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8));
            var nextRun = phTimeNow.Date.AddDays(1).AddHours(2); // Next 2 AM
            var initialDelay = nextRun - phTimeNow;

            _timer = new Timer(async _ => await DoBackupAsync("System (Automated)"), null, initialDelay, TimeSpan.FromDays(1));

            return Task.CompletedTask;
        }

        public async Task<string?> CreateManualBackupAsync(string initiatedBy, string extension = "sql")
        {
            return await DoBackupAsync(initiatedBy, extension);
        }

        private async Task<string?> DoBackupAsync(string initiatedBy, string extension = "sql")
        {
            // Sanitize extension
            extension = extension.TrimStart('.').ToLower();
            if (extension != "sql" && extension != "mysql") extension = "sql";

            // Use PHT (UTC+8) for filename logic
            var phTimeNow = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8));
            string fileName = $"backup_{phTimeNow:yyyyMMdd_HHmmss}.{extension}";
            string filePath = Path.Combine(_backupFolder, fileName);

            try
            {
                if (_connectionString.Contains("TO_BE_CONFIGURED"))
                {
                    _logger.LogWarning("Database connection not configured. Skipping backup.");
                    return null;
                }

                _logger.LogInformation($"Starting database backup to {filePath}");
                
                using (var conn = new MySqlConnection(_connectionString))
                {
                    await conn.OpenAsync();
                    
                    using (var cmd = new MySqlCommand())
                    {
                        cmd.Connection = conn;
                        var mb = new MySqlBackup(cmd);
                        mb.ExportToFile(filePath);
                    }
                }

                using (var scope = _scopeFactory.CreateScope())
                {
                    var auditLogService = scope.ServiceProvider.GetRequiredService<AuditLogService>();
                    await auditLogService.LogActionAsync("Database Backup", initiatedBy, fileName, "Full SQL Dump created successfully.");
                }

                _logger.LogInformation("Database backup completed successfully.");
                return fileName;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during database backup.");
                
                using (var scope = _scopeFactory.CreateScope())
                {
                    var auditLogService = scope.ServiceProvider.GetRequiredService<AuditLogService>();
                    await auditLogService.LogActionAsync("Database Backup Failed", initiatedBy, fileName, ex.Message);
                }
                
                return null;
            }
        }

        public List<string> GetBackupFiles()
        {
            if (!Directory.Exists(_backupFolder)) return new List<string>();
            var extensions = new[] { "*.sql", "*.mysql" };
            return extensions.SelectMany(ext => Directory.GetFiles(_backupFolder, ext))
                            .Select(Path.GetFileName)
                            .Where(f => f != null)
                            .OrderByDescending(f => f)
                            .ToList()!;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Database Backup Service is stopping.");
            _timer?.Change(Timeout.Infinite, 0);
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            _timer?.Dispose();
        }
    }

    // Simple MySqlBackup implementation if no library is available
    public class MySqlBackup
    {
        private readonly MySqlCommand _cmd;
        public MySqlBackup(MySqlCommand cmd) { _cmd = cmd; }

        public void ExportToFile(string filePath)
        {
            var sb = new StringBuilder();
            var conn = _cmd.Connection;

            sb.AppendLine("-- Database Backup");
            sb.AppendLine($"-- Generated (System Time): {DateTime.Now}");
            sb.AppendLine($"-- PH Time: {DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8))}");
            sb.AppendLine();

            // 1. Get all tables
            var tables = new List<string>();
            _cmd.CommandText = "SHOW TABLES";
            using (var reader = _cmd.ExecuteReader())
            {
                while (reader.Read()) 
                {
                    if (!reader.IsDBNull(0))
                        tables.Add(reader.GetString(0));
                }
            }

            foreach (var table in tables)
            {
                sb.AppendLine($"-- Table structure for {table}");
                sb.AppendLine($"DROP TABLE IF EXISTS `{table}`;");
                
                _cmd.CommandText = $"SHOW CREATE TABLE `{table}`";
                using (var reader = _cmd.ExecuteReader())
                {
                    if (reader.Read() && !reader.IsDBNull(1)) 
                        sb.AppendLine(reader.GetString(1) + ";");
                }
                sb.AppendLine();

                sb.AppendLine($"-- Dumping data for table {table}");
                _cmd.CommandText = $"SELECT * FROM `{table}`";
                using (var reader = _cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var values = new List<string>();
                        for (int i = 0; i < reader.FieldCount; i++)
                        {
                            var val = reader[i];
                            if (val == DBNull.Value || val == null) values.Add("NULL");
                            else if (val is string || val is DateTime) values.Add($"'{val.ToString()?.Replace("'", "''") ?? ""}'");
                            else if (val is bool b) values.Add(b ? "1" : "0");
                            else values.Add(val.ToString() ?? "");
                        }
                        sb.AppendLine($"INSERT INTO `{table}` VALUES ({string.Join(", ", values)});");
                    }
                }
                sb.AppendLine();
            }

            File.WriteAllText(filePath, sb.ToString());
        }
    }
}
