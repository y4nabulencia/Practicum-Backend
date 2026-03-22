using Microsoft.AspNetCore.Mvc;
using LicenseApi.Models;
using LicenseApi.Services;
using MySql.Data.MySqlClient;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace LicenseApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class SetupController : ControllerBase
    {
        private readonly ConfigurationService _configService;
        private readonly LicenseService _licenseService;
        private readonly IConfiguration _configuration;

        public SetupController(ConfigurationService configService, LicenseService licenseService, IConfiguration configuration)
        {
            _configService = configService;
            _licenseService = licenseService;
            _configuration = configuration;
        }

        [HttpGet("status")]
        public async Task<IActionResult> GetSetupStatus()
        {
            var isCompleted = await _configService.IsSetupCompleted();
            return Ok(new { setupCompleted = isCompleted });
        }

        [HttpGet("config")]
        public async Task<IActionResult> GetConfiguration()
        {
            var config = await _configService.GetConfiguration();
            if (config == null)
            {
                return Ok(new
                {
                    apiHost = "localhost",
                    apiPort = 5000,
                    frontendUrl = "",
                    signalRUrl = "",
                    setupCompleted = false
                });
            }

            return Ok(new
            {
                apiHost = config.ApiHost,
                apiPort = config.ApiPort,
                frontendUrl = config.FrontendUrl,
                signalRUrl = config.SignalRUrl,
                adminPath = config.AdminPath,
                setupCompleted = config.SetupCompleted
            });
        }

        [HttpPost("test-database")]
        public async Task<IActionResult> TestDatabaseConnection([FromBody] DatabaseTestRequest request)
        {
            try
            {
                var success = await _configService.TestDatabaseConnection(
                    request.Server,
                    request.Database,
                    request.User,
                    request.Password,
                    request.Port
                );

                if (success)
                {
                    return Ok(new { success = true, message = "Database connection successful! The database and core tables have been prepared." });
                }

                return BadRequest(new { success = false, message = "Failed to connect to database. Please check your credentials." });
            }
            catch (Exception ex)
            {
                return BadRequest(new { success = false, message = $"Connection error: {ex.Message}" });
            }
        }

        [HttpPost("validate-master-key")]
        public IActionResult ValidateMasterKey([FromBody] MasterKeyRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Key))
                return BadRequest(new { success = false, message = "Key is required." });

            // Simple institutional buyout checksum validation
            // Logic: Key must start with "TIMETABLE-BUYOUT-" and have a certain length
            if (request.Key.StartsWith("TIMETABLE-BUYOUT-") && request.Key.Length > 20)
            {
                return Ok(new { success = true, message = "Master Perpetual Key validated successfully." });
            }

            return BadRequest(new { success = false, message = "Invalid Master Perpetual Key. Please contact the developer." });
        }

        [HttpPost("test-connection")]
        public IActionResult TestApiConnection()
        {
            return Ok(new { success = true, message = "API is reachable!", timestamp = DateTime.Now });
        }

        [HttpPost("initialize")]
        public async Task<IActionResult> InitializeSystem([FromBody] SetupRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.DatabaseServer) ||
                    string.IsNullOrWhiteSpace(request.DatabaseName) ||
                    string.IsNullOrWhiteSpace(request.SuperAdminUsername) ||
                    string.IsNullOrWhiteSpace(request.SuperAdminPassword) ||
                    string.IsNullOrWhiteSpace(request.MasterActivationKey))
                {
                    return BadRequest(new { success = false, message = "All required fields must be filled, including the Master Activation Key." });
                }

                // Verify Master Key one last time
                if (!request.MasterActivationKey.StartsWith("TIMETABLE-BUYOUT-") || request.MasterActivationKey.Length <= 20)
                {
                    return BadRequest(new { success = false, message = "Invalid Master Perpetual Key. Initialization aborted." });
                }

                // Check if setup is already completed
                if (await _configService.IsSetupCompleted())
                {
                    return BadRequest(new { success = false, message = "Setup has already been completed." });
                }

                // Test database connection
                var dbConnected = await _configService.TestDatabaseConnection(
                    request.DatabaseServer,
                    request.DatabaseName,
                    request.DatabaseUser,
                    request.DatabasePassword,
                    request.DatabasePort
                );

                if (!dbConnected)
                {
                    return BadRequest(new { success = false, message = "Database connection failed. Please verify your credentials." });
                }

                // Ensure all tables exist before migrations or super admin creation
                using (var conn = new MySqlConnection($"server={request.DatabaseServer};port={request.DatabasePort};database={request.DatabaseName};user={request.DatabaseUser};password={request.DatabasePassword};"))
                {
                    await conn.OpenAsync();
                    await LicenseService.EnsureTablesExistAsync(conn);
                }

                // Run migrations
                await RunMigrations(request.DatabaseServer, request.DatabaseName, request.DatabaseUser, request.DatabasePassword, request.DatabasePort);

                // Save configuration
                var configSaved = await _configService.SaveConfiguration(request);
                if (!configSaved)
                {
                    return StatusCode(500, new { success = false, message = "Failed to save configuration." });
                }

                // Create super admin account
                var adminCreated = await CreateSuperAdmin(request);
                if (!adminCreated)
                {
                    return StatusCode(500, new { success = false, message = "Configuration saved but failed to create super admin account." });
                }

                return Ok(new
                {
                    success = true,
                    message = "System setup completed successfully!",
                    superAdminUsername = request.SuperAdminUsername
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = $"Setup failed: {ex.Message}" });
            }
        }

        private async Task RunMigrations(string server, string database, string user, string password, int port)
        {
            try
            {
                var connectionString = $"server={server};port={port};database={database};user={user};password={password};";
                using var conn = new MySqlConnection(connectionString);
                await conn.OpenAsync();

                // Read and execute migration scripts in order
                var migrationsDir = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "Migrations");
                if (System.IO.Directory.Exists(migrationsDir))
                {
                    var migrationFiles = System.IO.Directory.GetFiles(migrationsDir, "*.sql")
                        .OrderBy(f => f)
                        .ToList();

                    foreach (var migrationPath in migrationFiles)
                    {
                        Console.WriteLine($"Executing migration: {System.IO.Path.GetFileName(migrationPath)}");
                        string sql = await System.IO.File.ReadAllTextAsync(migrationPath);
                        
                        // Use MySqlScript to handle multi-statement files correctly
                        var script = new MySqlScript(conn, sql);
                        await script.ExecuteAsync();
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Migration error: {ex.Message}");
                throw;
            }
        }

        private async Task<bool> CreateSuperAdmin(SetupRequest request)
        {
            try
            {
                var connectionString = $"server={request.DatabaseServer};port={request.DatabasePort};database={request.DatabaseName};user={request.DatabaseUser};password={request.DatabasePassword};";
                using var conn = new MySqlConnection(connectionString);
                await conn.OpenAsync();

                // Generate license for super admin
                var licenseKey = _licenseService.GenerateLicenseKey();

                // Create Global Systems Administration department if not exists
                string deptQuery = @"INSERT INTO departments (DepartmentId, DepartmentName, Category) 
                                    VALUES ('SYSTEM-9999', 'Global Systems Administration', 'Management')
                                    ON DUPLICATE KEY UPDATE DepartmentId=DepartmentId";
                using var deptCmd = new MySqlCommand(deptQuery, conn);
                await deptCmd.ExecuteNonQueryAsync();

                // Check if license already exists
                string checkLicenseQuery = "SELECT COUNT(*) FROM licenses WHERE assigned_to = @username OR email = @email";
                using var checkLicCmd = new MySqlCommand(checkLicenseQuery, conn);
                checkLicCmd.Parameters.AddWithValue("@username", request.SuperAdminUsername);
                checkLicCmd.Parameters.AddWithValue("@email", request.SuperAdminEmail);
                var licenseExists = Convert.ToInt32(await checkLicCmd.ExecuteScalarAsync()) > 0;

                if (!licenseExists)
                {
                    // Create license
                    string licenseQuery = @"INSERT INTO licenses 
                                           (license_key, license_type, department_id, department, is_active, issue_date, expiry_date, assigned_to, email) 
                                           VALUES (@key, 'Department', 'SYSTEM-9999', 'Global Systems Administration', 1, NOW(), DATE_ADD(NOW(), INTERVAL 100 YEAR), @username, @email)";
                    using var licCmd = new MySqlCommand(licenseQuery, conn);
                    licCmd.Parameters.AddWithValue("@key", licenseKey);
                    licCmd.Parameters.AddWithValue("@username", request.SuperAdminUsername);
                    licCmd.Parameters.AddWithValue("@email", request.SuperAdminEmail);
                    await licCmd.ExecuteNonQueryAsync();
                }

                // Create or update super admin user in 'clients' table
                string userQuery = @"INSERT INTO clients 
                                    (username, password, email, role, DepartmentId, is_active, account_type) 
                                    VALUES (@username, @password, @email, 'Super', 'SYSTEM-9999', 1, 'Department')
                                    ON DUPLICATE KEY UPDATE 
                                    password = @password, email = @email, role = 'Super', is_active = 1";
                using var userCmd = new MySqlCommand(userQuery, conn);
                userCmd.Parameters.AddWithValue("@username", request.SuperAdminUsername);
                userCmd.Parameters.AddWithValue("@password", request.SuperAdminPassword); // Should be hashed in production
                userCmd.Parameters.AddWithValue("@email", request.SuperAdminEmail);
                await userCmd.ExecuteNonQueryAsync();

                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Super admin creation error: {ex.Message}");
                return false;
            }
        }
    }
}
