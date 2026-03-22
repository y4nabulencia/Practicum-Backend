using MySql.Data.MySqlClient;
using LicenseApi.Models;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.SignalR;
using LicenseApi.Hubs;

namespace LicenseApi.Services
{
    public class ConfigurationService
    {
        private readonly IConfiguration _configuration;
        private readonly IHubContext<NotificationHub> _hubContext;
        private readonly string _configPath;
        private const string EncryptionKey = "TimetableSystem2024SecureKey!@#"; // Should be in secure storage

        public ConfigurationService(IConfiguration configuration, IHubContext<NotificationHub> hubContext)
        {
            _configuration = configuration;
            _hubContext = hubContext;
            _configPath = Path.Combine(Directory.GetCurrentDirectory(), "appsettings.json");
        }

        public async Task<bool> IsSetupCompleted()
        {
            try
            {
                var connectionString = _configuration.GetConnectionString("DefaultConnection");
                if (string.IsNullOrEmpty(connectionString) || connectionString.Contains("TO_BE_CONFIGURED"))
                {
                    return false;
                }

                using var conn = new MySqlConnection(connectionString);
                await conn.OpenAsync();

                string query = "SELECT setting_value FROM system_settings WHERE setting_key = 'setup_completed'";
                using var cmd = new MySqlCommand(query, conn);
                var result = await cmd.ExecuteScalarAsync();

                return result?.ToString()?.ToLower() == "true";
            }
            catch
            {
                return false;
            }
        }

        public async Task<bool> TestDatabaseConnection(string server, string database, string user, string password, int port = 3306)
        {
            try
            {
                // First connect to the server without a database to ensure it exists
                var serverOnlyConnString = $"server={server};port={port};user={user};password={password};";
                using (var serverConn = new MySqlConnection(serverOnlyConnString))
                {
                    await serverConn.OpenAsync();
                    
                    // Create database if it doesn't exist
                    string createDbQuery = $"CREATE DATABASE IF NOT EXISTS `{database}`";
                    using (var cmd = new MySqlCommand(createDbQuery, serverConn))
                    {
                        await cmd.ExecuteNonQueryAsync();
                    }
                }

                // Now connect to the specific database
                var connectionString = $"server={server};port={port};database={database};user={user};password={password};";
                using (var conn = new MySqlConnection(connectionString))
                {
                    await conn.OpenAsync();
                    
                    // Ensure core layout/settings table exists immediately during test
                    await LicenseService.EnsureTablesExistAsync(conn);
                    
                    return true;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Setup] Database test/creation failed: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> SaveConfiguration(SetupRequest setup)
        {
            try
            {
                // Build connection string
                var connectionString = $"server={setup.DatabaseServer};port={setup.DatabasePort};database={setup.DatabaseName};user={setup.DatabaseUser};password={setup.DatabasePassword};";

                // Test connection first
                if (!await TestDatabaseConnection(setup.DatabaseServer, setup.DatabaseName, setup.DatabaseUser, setup.DatabasePassword, setup.DatabasePort))
                {
                    return false;
                }

                // Update appsettings.json
                var json = await File.ReadAllTextAsync(_configPath);
                var jsonDoc = JsonDocument.Parse(json);
                var root = jsonDoc.RootElement.Clone();

                var options = new JsonWriterOptions { Indented = true };
                using var stream = new MemoryStream();
                using (var writer = new Utf8JsonWriter(stream, options))
                {
                    writer.WriteStartObject();

                    foreach (var property in root.EnumerateObject())
                    {
                        if (property.Name == "ConnectionStrings")
                        {
                            writer.WriteStartObject("ConnectionStrings");
                            writer.WriteString("DefaultConnection", connectionString);
                            writer.WriteString("ReadConnection", connectionString); // Defaults to same, can be overridden by MIS
                            writer.WriteEndObject();
                        }
                        else if (property.Name == "ApiSettings")
                        {
                            writer.WriteStartObject("ApiSettings");
                            writer.WriteString("Host", setup.ApiHost);
                            writer.WriteNumber("Port", setup.ApiPort);
                            writer.WriteString("FrontendUrl", setup.FrontendUrl);
                            writer.WriteString("SignalRUrl", setup.SignalRUrl);
                            writer.WriteString("AdminPath", setup.AdminPath);
                            writer.WriteEndObject();
                        }
                        else
                        {
                            property.WriteTo(writer);
                        }
                    }

                    writer.WriteEndObject();
                }

                var updatedJson = Encoding.UTF8.GetString(stream.ToArray());
                await File.WriteAllTextAsync(_configPath, updatedJson);

                // Mark setup as completed in database
                using var conn = new MySqlConnection(connectionString);
                await conn.OpenAsync();

                string updateQuery = @"UPDATE system_settings 
                                      SET setting_value = 'true', updated_at = NOW(), updated_by = @user 
                                      WHERE setting_key = 'setup_completed'";
                using var cmd = new MySqlCommand(updateQuery, conn);
                cmd.Parameters.AddWithValue("@user", setup.SuperAdminUsername);
                await cmd.ExecuteNonQueryAsync();

                // Store Master Activation Key in database
                string keyQuery = @"INSERT INTO system_settings (setting_key, setting_value, updated_at, updated_by) 
                                   VALUES ('master_activation_key', @key, NOW(), @user)
                                   ON DUPLICATE KEY UPDATE setting_value = @key, updated_at = NOW(), updated_by = @user";
                using var keyCmd = new MySqlCommand(keyQuery, conn);
                keyCmd.Parameters.AddWithValue("@key", setup.MasterActivationKey);
                keyCmd.Parameters.AddWithValue("@user", setup.SuperAdminUsername);
                await keyCmd.ExecuteNonQueryAsync();

                // Store Admin Path in database as backup
                string pathQuery = @"INSERT INTO system_settings (setting_key, setting_value, updated_at, updated_by) 
                                    VALUES ('admin_path', @path, NOW(), @user)
                                    ON DUPLICATE KEY UPDATE setting_value = @path, updated_at = NOW(), updated_by = @user";
                using var pathCmd = new MySqlCommand(pathQuery, conn);
                pathCmd.Parameters.AddWithValue("@path", setup.AdminPath);
                pathCmd.Parameters.AddWithValue("@user", setup.SuperAdminUsername);
                await pathCmd.ExecuteNonQueryAsync();

                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Configuration save error: {ex.Message}");
                return false;
            }
        }

        public async Task<SystemConfiguration?> GetConfiguration()
        {
            try
            {
                var config = new SystemConfiguration
                {
                    ApiHost = _configuration["ApiSettings:Host"] ?? "localhost",
                    ApiPort = int.Parse(_configuration["ApiSettings:Port"] ?? "5000"),
                    FrontendUrl = _configuration["ApiSettings:FrontendUrl"] ?? "",
                    SignalRUrl = _configuration["ApiSettings:SignalRUrl"] ?? "",
                    AdminPath = _configuration["ApiSettings:AdminPath"] ?? "/admin",
                    SetupCompleted = await IsSetupCompleted()
                };

                // If specialized admin path is in DB but not in appsettings yet (though SaveConfiguration handles both)
                if (config.SetupCompleted)
                {
                    var connectionString = _configuration.GetConnectionString("DefaultConnection");
                    if (!string.IsNullOrEmpty(connectionString) && !connectionString.Contains("TO_BE_CONFIGURED"))
                    {
                        using var conn = new MySqlConnection(connectionString);
                        await conn.OpenAsync();
                        string query = "SELECT setting_value FROM system_settings WHERE setting_key = 'admin_path'";
                        using var cmd = new MySqlCommand(query, conn);
                        var dbPath = (await cmd.ExecuteScalarAsync())?.ToString();
                        if (!string.IsNullOrEmpty(dbPath)) config.AdminPath = dbPath;
                    }
                }

                return config;
            }
            catch
            {
                return null;
            }
        }

        public async Task<MaintenanceMode?> GetMaintenanceStatus()
        {
            try
            {
                var connectionString = _configuration.GetConnectionString("DefaultConnection");
                if (string.IsNullOrEmpty(connectionString)) return null;

                using var conn = new MySqlConnection(connectionString);
                await conn.OpenAsync();

                string query = @"SELECT setting_value FROM system_settings WHERE setting_key = 'maintenance_mode'";
                using var cmd = new MySqlCommand(query, conn);
                var isEnabled = (await cmd.ExecuteScalarAsync())?.ToString()?.ToLower() == "true";

                string msgQuery = @"SELECT setting_value FROM system_settings WHERE setting_key = 'maintenance_message'";
                using var msgCmd = new MySqlCommand(msgQuery, conn);
                var message = (await msgCmd.ExecuteScalarAsync())?.ToString() ?? "System is undergoing maintenance.";

                string endQuery = @"SELECT setting_value FROM system_settings WHERE setting_key = 'maintenance_scheduled_end'";
                using var endCmd = new MySqlCommand(endQuery, conn);
                var scheduledEndStr = (await endCmd.ExecuteScalarAsync())?.ToString();
                DateTime? scheduledEnd = string.IsNullOrEmpty(scheduledEndStr) ? null : DateTime.Parse(scheduledEndStr);

                return new MaintenanceMode
                {
                    IsEnabled = isEnabled,
                    Message = message,
                    AllowAdminBypass = true,
                    ScheduledEnd = scheduledEnd
                };
            }
            catch
            {
                return null;
            }
        }

        public async Task<bool> SetMaintenanceMode(bool enabled, string message, string initiatedBy, DateTime? scheduledEnd = null)
        {
            try
            {
                var connectionString = _configuration.GetConnectionString("DefaultConnection");
                using var conn = new MySqlConnection(connectionString);
                await conn.OpenAsync();

                // Update maintenance mode setting
                string updateQuery = @"UPDATE system_settings 
                                      SET setting_value = @enabled, updated_at = NOW(), updated_by = @user 
                                      WHERE setting_key = 'maintenance_mode'";
                using var cmd = new MySqlCommand(updateQuery, conn);
                cmd.Parameters.AddWithValue("@enabled", enabled.ToString().ToLower());
                cmd.Parameters.AddWithValue("@user", initiatedBy);
                await cmd.ExecuteNonQueryAsync();

                // Update message
                string msgQuery = @"UPDATE system_settings 
                                   SET setting_value = @message, updated_at = NOW(), updated_by = @user 
                                   WHERE setting_key = 'maintenance_message'";
                using var msgCmd = new MySqlCommand(msgQuery, conn);
                msgCmd.Parameters.AddWithValue("@message", message);
                msgCmd.Parameters.AddWithValue("@user", initiatedBy);
                await msgCmd.ExecuteNonQueryAsync();

                // Update scheduled end
                string endUpdateQuery = @"INSERT INTO system_settings (setting_key, setting_value, updated_at, updated_by) 
                                         VALUES ('maintenance_scheduled_end', @end, NOW(), @user)
                                         ON DUPLICATE KEY UPDATE setting_value = @end, updated_at = NOW(), updated_by = @user";
                using var endCmd = new MySqlCommand(endUpdateQuery, conn);
                endCmd.Parameters.AddWithValue("@end", scheduledEnd?.ToString("yyyy-MM-dd HH:mm:ss") ?? (object)DBNull.Value);
                endCmd.Parameters.AddWithValue("@user", initiatedBy);
                await endCmd.ExecuteNonQueryAsync();

                // Log to history
                string historyQuery = @"INSERT INTO maintenance_history 
                                       (started_at, reason, message, initiated_by, status, scheduled_end) 
                                       VALUES (@start, @reason, @message, @user, @status, @schedEnd)";
                using var histCmd = new MySqlCommand(historyQuery, conn);
                histCmd.Parameters.AddWithValue("@start", enabled ? DateTime.Now : (object)DBNull.Value);
                histCmd.Parameters.AddWithValue("@reason", enabled ? "Manual activation" : "Manual deactivation");
                histCmd.Parameters.AddWithValue("@message", message);
                histCmd.Parameters.AddWithValue("@user", initiatedBy);
                histCmd.Parameters.AddWithValue("@status", enabled ? "active" : "completed");
                histCmd.Parameters.AddWithValue("@schedEnd", scheduledEnd ?? (object)DBNull.Value);
                await histCmd.ExecuteNonQueryAsync();

                // Broadcast maintenance status to all clients
                await _hubContext.Clients.All.SendAsync("MaintenanceStatusChanged", new
                {
                    IsEnabled = enabled,
                    Message = message,
                    ScheduledEnd = scheduledEnd
                });

                return true;
            }
            catch
            {
                return false;
            }
        }

        private string Encrypt(string plainText)
        {
            using var aes = Aes.Create();
            aes.Key = Encoding.UTF8.GetBytes(EncryptionKey.PadRight(32).Substring(0, 32));
            aes.IV = new byte[16];

            using var encryptor = aes.CreateEncryptor(aes.Key, aes.IV);
            using var ms = new MemoryStream();
            using var cs = new CryptoStream(ms, encryptor, CryptoStreamMode.Write);
            using (var sw = new StreamWriter(cs))
            {
                sw.Write(plainText);
            }
            return Convert.ToBase64String(ms.ToArray());
        }

        private string Decrypt(string cipherText)
        {
            using var aes = Aes.Create();
            aes.Key = Encoding.UTF8.GetBytes(EncryptionKey.PadRight(32).Substring(0, 32));
            aes.IV = new byte[16];

            using var decryptor = aes.CreateDecryptor(aes.Key, aes.IV);
            using var ms = new MemoryStream(Convert.FromBase64String(cipherText));
            using var cs = new CryptoStream(ms, decryptor, CryptoStreamMode.Read);
            using var sr = new StreamReader(cs);
            return sr.ReadToEnd();
        }
    }
}
