using Microsoft.AspNetCore.Mvc;
using LicenseApi.Services;
using MySql.Data.MySqlClient;

namespace LicenseApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class InfrastructureController : ControllerBase
    {
        private readonly DatabaseBackupService _backupService;
        private readonly IConfiguration _configuration;

        public InfrastructureController(DatabaseBackupService backupService, IConfiguration configuration)
        {
            _backupService = backupService;
            _configuration = configuration;
        }

        [HttpGet("health")]
        public async Task<IActionResult> GetSystemHealth()
        {
            var connectionString = _configuration.GetConnectionString("DefaultConnection");
            bool dbConnected = false;
            string dbVersion = "Unknown";

            try
            {
                using var conn = new MySqlConnection(connectionString);
                await conn.OpenAsync();
                dbConnected = true;
                
                using var cmd = new MySqlCommand("SELECT VERSION()", conn);
                dbVersion = (await cmd.ExecuteScalarAsync())?.ToString() ?? "Unknown";
            }
            catch { }

            return Ok(new
            {
                DatabaseStatus = dbConnected ? "Online" : "Offline",
                DatabaseVersion = dbVersion,
                LastBackup = _backupService.GetBackupFiles().FirstOrDefault() ?? "None",
                ServerTime = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8)).DateTime,
                BackupCount = _backupService.GetBackupFiles().Count
            });
        }

        [HttpGet("backups")]
        public IActionResult GetBackups()
        {
            return Ok(_backupService.GetBackupFiles());
        }

        [HttpPost("backups/generate")]
        public async Task<IActionResult> GenerateBackup([FromQuery] string initiatedBy, [FromQuery] string extension = "sql")
        {
            var result = await _backupService.CreateManualBackupAsync(initiatedBy, extension);
            if (result != null) return Ok(new { success = true, fileName = result });
            return StatusCode(500, "Backup failed");
        }

        [HttpGet("backups/download/{fileName}")]
        public IActionResult DownloadBackup(string fileName)
        {
            var backupFolder = Path.Combine(Directory.GetCurrentDirectory(), "Backups");
            var filePath = Path.Combine(backupFolder, fileName);

            if (!System.IO.File.Exists(filePath)) return NotFound();

            var bytes = System.IO.File.ReadAllBytes(filePath);
            return File(bytes, "application/sql", fileName);
        }
    }
}
