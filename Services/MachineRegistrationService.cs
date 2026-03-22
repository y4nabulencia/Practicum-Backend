using MySql.Data.MySqlClient;
using LicenseApi.Models;
using System.Data;
using Microsoft.AspNetCore.SignalR;
using LicenseApi.Hubs;

namespace LicenseApi.Services
{
    public class MachineRegistrationService
    {
        private readonly string _connectionString;
        private readonly IHubContext<NotificationHub> _hubContext;
        private const int RESET_COOLDOWN_HOURS = 24;
        private const int SUSPICIOUS_RESET_THRESHOLD = 3;

        public MachineRegistrationService(IConfiguration configuration, IHubContext<NotificationHub> hubContext)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") 
                ?? "server=localhost;userid=root;password=;database=timetable_system";
            _hubContext = hubContext;
        }

        // Register new machine to department
        public async Task<bool> RegisterMachineAsync(string hwid, string departmentId, string departmentName, string registeredBy)
        {
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                await connection.OpenAsync();

                using var transaction = await connection.BeginTransactionAsync();

                try
                {
                    // 1. Deactivate any existing active registration for this HWID
                    var deactivateQuery = "UPDATE MachineRegistrations SET IsActive = 0 WHERE HWID = @hwid AND IsActive = 1";
                    using var deactivateCmd = new MySqlCommand(deactivateQuery, connection, transaction);
                    deactivateCmd.Parameters.AddWithValue("@hwid", hwid);
                    await deactivateCmd.ExecuteNonQueryAsync();

                    // 2. Insert the new registration
                    var query = @"INSERT INTO MachineRegistrations 
                        (HWID, DepartmentId, DepartmentName, RegisteredAt, LastUsedAt, RegisteredBy, IsActive) 
                        VALUES (@hwid, @deptId, @deptName, @now, @now, @regBy, 1)";

                    using var cmd = new MySqlCommand(query, connection, transaction);
                    cmd.Parameters.AddWithValue("@hwid", hwid);
                    cmd.Parameters.AddWithValue("@deptId", departmentId);
                    cmd.Parameters.AddWithValue("@deptName", departmentName);
                    cmd.Parameters.AddWithValue("@now", DateTime.UtcNow);
                    cmd.Parameters.AddWithValue("@regBy", registeredBy);

                    await cmd.ExecuteNonQueryAsync();
                    await transaction.CommitAsync();

                    await _hubContext.Clients.All.SendAsync("AdminDataRefreshed");
                    return true;
                }
                catch (Exception)
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[MachineReg] Failed to register machine: {ex.Message}");
                return false;
            }
        }

        // Get machine registration by HWID
        public async Task<MachineRegistration?> GetMachineRegistrationAsync(string hwid)
        {
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                await connection.OpenAsync();

                var query = "SELECT * FROM MachineRegistrations WHERE HWID = @hwid AND IsActive = 1";
                using var cmd = new MySqlCommand(query, connection);
                cmd.Parameters.AddWithValue("@hwid", hwid);

                using var reader = await cmd.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    return new MachineRegistration
                    {
                        Id = reader.GetInt32("Id"),
                        HWID = reader.GetString("HWID"),
                        DepartmentId = reader.GetString("DepartmentId"),
                        DepartmentName = reader.GetString("DepartmentName"),
                        RegisteredAt = reader.GetDateTime("RegisteredAt"),
                        LastUsedAt = reader.GetDateTime("LastUsedAt"),
                        RegisteredBy = reader.IsDBNull("RegisteredBy") ? null : reader.GetString("RegisteredBy"),
                        ResetCount = reader.GetInt32("ResetCount"),
                        LastResetAt = reader.IsDBNull("LastResetAt") ? null : reader.GetDateTime("LastResetAt"),
                        LastResetBy = reader.IsDBNull("LastResetBy") ? null : reader.GetString("LastResetBy"),
                        IsActive = reader.GetBoolean("IsActive"),
                        Notes = reader.IsDBNull("Notes") ? null : reader.GetString("Notes")
                    };
                }
                return null;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[MachineReg] Failed to get machine registration: {ex.Message}");
                return null;
            }
        }

        // Update last used timestamp
        public async Task<bool> UpdateLastUsedAsync(string hwid)
        {
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                await connection.OpenAsync();

                var query = "UPDATE MachineRegistrations SET LastUsedAt = @now WHERE HWID = @hwid";
                using var cmd = new MySqlCommand(query, connection);
                cmd.Parameters.AddWithValue("@now", DateTime.UtcNow);
                cmd.Parameters.AddWithValue("@hwid", hwid);

                await cmd.ExecuteNonQueryAsync();
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[MachineReg] Failed to update last used: {ex.Message}");
                return false;
            }
        }

        // Check if machine can be reset (cooldown check)
        public async Task<(bool CanReset, int HoursRemaining)> CanResetMachineAsync(string hwid)
        {
            var machine = await GetMachineRegistrationAsync(hwid);
            if (machine == null) return (true, 0);

            if (machine.LastResetAt.HasValue)
            {
                var hoursSinceReset = (DateTime.UtcNow - machine.LastResetAt.Value).TotalHours;
                if (hoursSinceReset < RESET_COOLDOWN_HOURS)
                {
                    int hoursRemaining = (int)Math.Ceiling(RESET_COOLDOWN_HOURS - hoursSinceReset);
                    return (false, hoursRemaining);
                }
            }

            return (true, 0);
        }

        // Reset machine registration (admin only)
        public async Task<MachineResetResponse> ResetMachineAsync(string hwid, string adminUsername, string reason)
        {
            try
            {
                var (canReset, hoursRemaining) = await CanResetMachineAsync(hwid);
                if (!canReset)
                {
                    return new MachineResetResponse
                    {
                        Success = false,
                        Message = $"Reset cooldown active. Please wait {hoursRemaining} more hours.",
                        CooldownHoursRemaining = hoursRemaining
                    };
                }

                using var connection = new MySqlConnection(_connectionString);
                await connection.OpenAsync();

                // Deactivate old registration
                var deactivateQuery = @"UPDATE MachineRegistrations 
                    SET IsActive = 0, 
                        LastResetAt = @now, 
                        LastResetBy = @admin,
                        ResetCount = ResetCount + 1,
                        Notes = CONCAT(IFNULL(Notes, ''), '\n[', @now, '] Reset by ', @admin, ': ', @reason)
                    WHERE HWID = @hwid";

                using var cmd = new MySqlCommand(deactivateQuery, connection);
                cmd.Parameters.AddWithValue("@now", DateTime.UtcNow);
                cmd.Parameters.AddWithValue("@admin", adminUsername);
                cmd.Parameters.AddWithValue("@reason", reason);
                cmd.Parameters.AddWithValue("@hwid", hwid);

                await cmd.ExecuteNonQueryAsync();

                // Check if reset count is suspicious
                var machine = await GetMachineRegistrationAsync(hwid);
                string warningMessage = "";
                if (machine != null && machine.ResetCount >= SUSPICIOUS_RESET_THRESHOLD)
                {
                    warningMessage = $" ⚠️ Warning: This machine has been reset {machine.ResetCount} times.";
                }

                // Signal admins to refresh their machine list
                await _hubContext.Clients.All.SendAsync("AdminDataRefreshed");

                return new MachineResetResponse
                {
                    Success = true,
                    Message = $"Machine registration reset successfully. User can now register to a new department.{warningMessage}"
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[MachineReg] Failed to reset machine: {ex.Message}");
                return new MachineResetResponse
                {
                    Success = false,
                    Message = $"Failed to reset machine: {ex.Message}"
                };
            }
        }

        // Get all machine registrations (admin)
        public async Task<List<MachineInfo>> GetAllRegistrationsAsync()
        {
            var machines = new List<MachineInfo>();
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                await connection.OpenAsync();

                var query = "SELECT * FROM MachineRegistrations WHERE IsActive = 1 ORDER BY LastUsedAt DESC";
                using var cmd = new MySqlCommand(query, connection);
                using var reader = await cmd.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    var hwid = reader.GetString("HWID");
                    var lastResetAt = reader.IsDBNull("LastResetAt") ? (DateTime?)null : reader.GetDateTime("LastResetAt");
                    
                    bool canReset = true;
                    string? cooldownMsg = null;

                    if (lastResetAt.HasValue)
                    {
                        var hoursSinceReset = (DateTime.UtcNow - lastResetAt.Value).TotalHours;
                        if (hoursSinceReset < RESET_COOLDOWN_HOURS)
                        {
                            canReset = false;
                            int hoursRemaining = (int)Math.Ceiling(RESET_COOLDOWN_HOURS - hoursSinceReset);
                            cooldownMsg = $"Cooldown: {hoursRemaining}h remaining";
                        }
                    }

                    machines.Add(new MachineInfo
                    {
                        HWID = hwid,
                        DepartmentName = reader.GetString("DepartmentName"),
                        RegisteredBy = reader.IsDBNull("RegisteredBy") ? null : reader.GetString("RegisteredBy"),
                        LastUsedAt = reader.GetDateTime("LastUsedAt"),
                        ResetCount = reader.GetInt32("ResetCount"),
                        CanReset = canReset,
                        CooldownMessage = cooldownMsg
                    });
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[MachineReg] Failed to get all registrations: {ex.Message}");
            }

            return machines;
        }

        // Create the MachineRegistrations and WorkstationRequests tables if they don't exist
        public async Task EnsureTableExistsAsync()
        {
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                await connection.OpenAsync();

                var createTableQuery = @"
                    CREATE TABLE IF NOT EXISTS MachineRegistrations (
                        Id INT AUTO_INCREMENT PRIMARY KEY,
                        HWID VARCHAR(255) NOT NULL,
                        DepartmentId VARCHAR(50) NOT NULL,
                        DepartmentName VARCHAR(255) NOT NULL,
                        RegisteredAt DATETIME NOT NULL,
                        LastUsedAt DATETIME NOT NULL,
                        RegisteredBy VARCHAR(255) NULL,
                        ResetCount INT DEFAULT 0,
                        LastResetAt DATETIME NULL,
                        LastResetBy VARCHAR(255) NULL,
                        IsActive BOOLEAN DEFAULT TRUE,
                        Notes TEXT NULL,
                        INDEX idx_hwid (HWID),
                        INDEX idx_department (DepartmentId),
                        INDEX idx_active (IsActive)
                    );

                    CREATE TABLE IF NOT EXISTS WorkstationRequests (
                        Id INT AUTO_INCREMENT PRIMARY KEY,
                        HWID VARCHAR(255) NOT NULL,
                        Username VARCHAR(255) NOT NULL,
                        CurrentDepartmentName VARCHAR(255) NOT NULL,
                        DepartmentName VARCHAR(255) NOT NULL,
                        Reason TEXT NOT NULL,
                        Status VARCHAR(50) DEFAULT 'Pending',
                        CreatedAt DATETIME DEFAULT CURRENT_TIMESTAMP,
                        AdminNotes TEXT NULL,
                        ResolvedBy VARCHAR(255) NULL,
                        INDEX idx_req_hwid (HWID),
                        INDEX idx_req_status (Status)
                    );";

                using var cmd = new MySqlCommand(createTableQuery, connection);
                await cmd.ExecuteNonQueryAsync();

                // Proactive Migration: Add CurrentDepartmentName if missing
                var checkColumnQuery = @"
                    SELECT COUNT(*) 
                    FROM information_schema.columns 
                    WHERE table_name = 'WorkstationRequests' 
                    AND column_name = 'CurrentDepartmentName'
                    AND table_schema = DATABASE();";
                
                using var checkCmd = new MySqlCommand(checkColumnQuery, connection);
                var exists = Convert.ToInt32(await checkCmd.ExecuteScalarAsync());

                if (exists == 0)
                {
                    var addColumnQuery = "ALTER TABLE WorkstationRequests ADD COLUMN CurrentDepartmentName VARCHAR(255) NOT NULL AFTER Username;";
                    using var addCmd = new MySqlCommand(addColumnQuery, connection);
                    await addCmd.ExecuteNonQueryAsync();
                    Console.WriteLine("[MachineReg] Migration: Added CurrentDepartmentName column.");
                }

                Console.WriteLine("[MachineReg] Tables ensured.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[MachineReg] Failed to create tables: {ex.Message}");
            }
        }

        // Submit a new workstation registration request
        public async Task<bool> SubmitWorkstationRequestAsync(WorkstationRegistrationRequest req)
        {
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                await connection.OpenAsync();

                var query = @"INSERT INTO WorkstationRequests 
                    (HWID, Username, CurrentDepartmentName, DepartmentName, Reason, Status) 
                    VALUES (@hwid, @user, @currDept, @dept, @reason, 'Pending')";

                using var cmd = new MySqlCommand(query, connection);
                cmd.Parameters.AddWithValue("@hwid", req.HWID);
                cmd.Parameters.AddWithValue("@user", req.Username);
                cmd.Parameters.AddWithValue("@currDept", req.CurrentDepartmentName);
                cmd.Parameters.AddWithValue("@dept", req.DepartmentName);
                cmd.Parameters.AddWithValue("@reason", req.Reason);

                await cmd.ExecuteNonQueryAsync();
                
                // Notify admins
                await _hubContext.Clients.All.SendAsync("NewWorkstationRequest");
                
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[MachineReg] Failed to submit workstation request: {ex.Message}");
                return false;
            }
        }

        // Get all workstation requests (admin)
        public async Task<List<WorkstationRequest>> GetAllWorkstationRequestsAsync()
        {
            var requests = new List<WorkstationRequest>();
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                await connection.OpenAsync();

                var query = "SELECT * FROM WorkstationRequests ORDER BY CreatedAt DESC";
                using var cmd = new MySqlCommand(query, connection);
                using var reader = await cmd.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    requests.Add(new WorkstationRequest
                    {
                        Id = reader.GetInt32("Id"),
                        HWID = reader.GetString("HWID"),
                        Username = reader.GetString("Username"),
                        CurrentDepartmentName = reader.GetString("CurrentDepartmentName"),
                        DepartmentName = reader.GetString("DepartmentName"),
                        Reason = reader.GetString("Reason"),
                        Status = reader.GetString("Status"),
                        CreatedAt = reader.GetDateTime("CreatedAt"),
                        AdminNotes = reader.IsDBNull("AdminNotes") ? null : reader.GetString("AdminNotes"),
                        ResolvedBy = reader.IsDBNull("ResolvedBy") ? null : reader.GetString("ResolvedBy")
                    });
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[MachineReg] Failed to get workstation requests: {ex.Message}");
            }
            return requests;
        }

        // Resolve a workstation request
        public async Task<bool> ResolveWorkstationRequestAsync(WorkstationRequestResolution res)
        {
            try
            {
                using var connection = new MySqlConnection(_connectionString);
                await connection.OpenAsync();

                // Get the request details first
                var getReqQuery = "SELECT * FROM WorkstationRequests WHERE Id = @id";
                using var getCmd = new MySqlCommand(getReqQuery, connection);
                getCmd.Parameters.AddWithValue("@id", res.RequestId);
                
                WorkstationRequest? req = null;
                using (var reader = await getCmd.ExecuteReaderAsync())
                {
                    if (await reader.ReadAsync())
                    {
                        req = new WorkstationRequest
                        {
                            Id = reader.GetInt32("Id"),
                            HWID = reader.GetString("HWID"),
                            Username = reader.GetString("Username"),
                            CurrentDepartmentName = reader.GetString("CurrentDepartmentName"),
                            DepartmentName = reader.GetString("DepartmentName"),
                            Reason = reader.GetString("Reason")
                        };
                    }
                }

                if (req == null) return false;

                // Update request status
                var updateQuery = @"UPDATE WorkstationRequests 
                    SET Status = @status, AdminNotes = @notes, ResolvedBy = @admin 
                    WHERE Id = @id";

                using var updateCmd = new MySqlCommand(updateQuery, connection);
                updateCmd.Parameters.AddWithValue("@status", res.Status);
                updateCmd.Parameters.AddWithValue("@notes", (object?)res.AdminNotes ?? DBNull.Value);
                updateCmd.Parameters.AddWithValue("@admin", res.AdminUsername);
                updateCmd.Parameters.AddWithValue("@id", res.RequestId);

                await updateCmd.ExecuteNonQueryAsync();

                // If approved, perform the actual registration
                if (res.Status == "Approved")
                {
                    // Find DepartmentId
                    var deptIdQuery = "SELECT DepartmentId FROM departments WHERE DepartmentName = @dept LIMIT 1";
                    using var deptIdCmd = new MySqlCommand(deptIdQuery, connection);
                    deptIdCmd.Parameters.AddWithValue("@dept", req.DepartmentName);
                    var deptId = (await deptIdCmd.ExecuteScalarAsync())?.ToString();

                    if (deptId != null)
                    {
                        await RegisterMachineAsync(req.HWID, deptId, req.DepartmentName, res.AdminUsername ?? "Admin");
                    }
                }

                await _hubContext.Clients.All.SendAsync("AdminDataRefreshed");
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[MachineReg] Failed to resolve workstation request: {ex.Message}");
                return false;
            }
        }
    }
}
