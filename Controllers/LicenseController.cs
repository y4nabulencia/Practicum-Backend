using Microsoft.AspNetCore.Mvc;
using LicenseApi.Services;
using LicenseApi.Models;
using Org.BouncyCastle.Ocsp;
using MySql.Data.MySqlClient;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace LicenseApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]

    public partial class LicenseController : ControllerBase
    {
        private readonly LicenseService _licenseService;
        private readonly MachineRegistrationService _machineRegService;

        public LicenseController(LicenseService licenseService, MachineRegistrationService machineRegService)
        {
            _licenseService = licenseService;
            _machineRegService = machineRegService;
        }

        [HttpGet("emergency-seed")]
        public async Task<IActionResult> EmergencySeed()
        {
            try
            {
                await _licenseService.EmergencySeedAsync();
                return Ok(new { 
                    success = true, 
                    message = "Emergency System Seed Successful!",
                    credentials = new {
                        username = "FMESD_Root",
                        password = "SuperAdmin123!"
                    },
                    license = "FMESD-MASTER-ROOT-2026-X"
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { 
                    success = false, 
                    message = "Seed Failed", 
                    error = ex.Message,
                    stack = ex.StackTrace,
                    inner = ex.InnerException?.Message
                });
            }
        }

        [HttpGet("debug/verify-seed")]
        public async Task<IActionResult> VerifySeed()
        {
            var users = await _licenseService.GetAllUsersAsync();
            var rootUser = users.FirstOrDefault(u => u.Username == "FMESD_Root");
            
            return Ok(new {
                totalUsers = users.Count,
                rootUserExists = rootUser != null,
                rootUserDetails = rootUser != null ? new {
                    username = rootUser.Username,
                    departmentId = rootUser.DepartmentId,
                    departmentName = rootUser.DepartmentName,
                    role = rootUser.Role,
                    accountType = rootUser.AccountType,
                    isActive = rootUser.IsActive
                } : null,
                allUsers = users.Select(u => new { u.Username, u.DepartmentName, u.Role }).ToList()
            });
        }

        [HttpPost("generate")]
        public async Task<IActionResult> Generate([FromBody] VoucherUpdateRequest req)
        {
            if (string.IsNullOrEmpty(req.Department))
                return BadRequest("Department is required.");


            DateTime expiry = req.ExpiryDate ?? new DateTime(9999, 12, 31, 23, 59, 59);

            string licenseKey = _licenseService.GenerateLicenseKey();
            await _licenseService.SaveLicenseToDBAsync(licenseKey, req.Username, req.Department, expiry, req.LicenseType);

            return Ok(new { licenseKey });
        }

        [HttpPost("admin/login")]
        [Obsolete("Use standard login with Role-Based Access Control instead.")]
        public IActionResult AdminLogin([FromBody] AdminLoginRequest req)
        {
            // This endpoint is being phased out for true RBAC
            // Returning 410 Gone to signal the frontend should use standard login
            return StatusCode(410, new { success = false, message = "This authentication method is deprecated. Please login with an authorized account." });
        }

        [HttpPost("validate-department")]
        public IActionResult ValidateLicenseWithDepartment([FromBody] LicenseValidationRequest req)
        {
            var IsValid = _licenseService.ValidateLicenseWithDepartment(req.LicenseKey, req.Department);

            if (!IsValid)
            {
                return Ok(new { IsValid = false, Reason = "License key not valid for this department" });
            }

            return Ok(new { IsValid = true, Reason = "License is valid for this department." });
        }

        [HttpGet("my-license/{username}")]
        public async Task<IActionResult> GetMyLicense(string username)
        {
            try
            {
                var license = await _licenseService.GetLicenseByUsernameAsync(username);
                if (license == null)
                {
                    return NotFound(new { message = "No license found for this user." });
                }

                return Ok(new
                {
                    licenseKey = license.LicenseKey,
                    username = license.Username,
                    department = license.Department,
                    issueDate = license.IssueDate,
                    expiryDate = license.ExpiryDate,
                    isActive = license.IsActive,
                    licenseType = license.LicenseType
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Failed to fetch license details.", error = ex.Message });
            }
        }

        // pull out all the data
        [HttpGet("all")]
        public async Task<IActionResult> GetAll()
        {
            await _licenseService.RunRenameMigrationAsync();
            var items = _licenseService.GetAllLicenses()
                .Select(l => new
                {
                    licenseKey = l.LicenseKey,
                    department = l.Department,
                    username = l.Username,
                    issueDate = l.IssueDate,
                    expiryDate = l.ExpiryDate,
                    isActive = l.IsActive,
                    hwid = l.HWID,
                    licenseType = l.LicenseType
                });

            return Ok(items);
        }

        [HttpPost("update-status")]
        public async Task<IActionResult> UpdateStatus([FromBody] LicenseStatusUpdate req)
        {
            // Verify requester is an admin or super
            var user = await _licenseService.GetUserByUsernameAsync(req.AdminUsername ?? "");
            if (user == null || (user.Role != "Super" && user.Role != "Admin"))
            {
                return Unauthorized(new { success = false, message = "Unauthorized access." });
            }

            bool success = await _licenseService.UpdateLicenseStatusAsync(req.LicenseKey, req.IsActive);
            if (success)
            {
                // Audit Log
                await _licenseService.LogAuditActionAsync(req.IsActive ? "License Restored" : "License Revoked", req.AdminUsername ?? "Admin", req.LicenseKey, req.IsActive ? "Status: Active" : "Status: Inactive");
                return Ok(new { message = "Status updated" });
            }
            return BadRequest(new { message = "Failed to update status" });
        }

        [HttpPost("validate")]
        public IActionResult ValidateLicense([FromBody] LicenseValidationRequest req)
        {
            try
            {
                if (string.IsNullOrEmpty(req.LicenseKey))
                {
                    return Ok(new LicenseValidationResult { IsValid = false, Reason = "License Key is required." });
                }

                var license = _licenseService.GetLicenseByKey(req.LicenseKey);

                if (license == null)
                {
                    return Ok(new LicenseValidationResult { IsValid = false, Reason = "License Key not found." });
                }

                if (!license.IsActive)
                {
                    return Ok(new LicenseValidationResult { IsValid = false, Reason = "License Key is currently inactive." });
                }

                if (!string.IsNullOrEmpty(license.HWID) &&
                    !string.Equals(license.HWID, req.HWID, StringComparison.OrdinalIgnoreCase) &&
                    license.LicenseType == "Individual")
                {
                    return Ok(new LicenseValidationResult { IsValid = false, Reason = "License Key is registered to another machine." });
                }

                if (license.ExpiryDate < DateTime.UtcNow)
                {
                    return Ok(new LicenseValidationResult { IsValid = false, Reason = "License Key is expired." });
                }

                if (license.LicenseType == "Department")
                {
                    if (string.IsNullOrEmpty(req.DepartmentId))
                    {
                        return Ok(new LicenseValidationResult
                        {
                            IsValid = false,
                            Reason = "Security Policy: Department ID is required for this license type."
                        });
                    }

                    if (!string.Equals(license.DepartmentId, req.DepartmentId, StringComparison.OrdinalIgnoreCase))
                    {
                        return Ok(new LicenseValidationResult
                        {
                            IsValid = false,
                            Reason = "Security Alert: Access Denied. This license is restricted to another department."
                        });
                    }
                }

                return Ok(new LicenseValidationResult
                {
                    IsValid = true,
                    Reason = "License is valid.",
                    ExpiryDate = license.ExpiryDate,
                    HWID = license.HWID,
                    AssignedTo = license.Username,
                    IsActive = license.IsActive,
                    DepartmentId = license.DepartmentId,
                    LicenseType = license.LicenseType
                });
            }
            catch (MySql.Data.MySqlClient.MySqlException ex)
            {
                return StatusCode(500, new LicenseValidationResult
                {
                    IsValid = false,
                    Reason = ex.Message
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new LicenseValidationResult
                {
                    IsValid = false,
                    Reason = ex.Message
                });
            }
        }

        [HttpPost("activate")]
        public IActionResult ActivateLicense([FromBody] LicenseValidationRequest req)
        {
            try
            {
                if (string.IsNullOrEmpty(req.LicenseKey))
                {
                    return Ok(new LicenseValidationResult { IsValid = false, Reason = "License Key is Required" });
                }

                var license = _licenseService.GetLicenseByKey(req.LicenseKey);
                if (license == null)
                {
                    return Ok(new LicenseValidationResult { IsValid = false, Reason = "License Key not found." });
                }

                if (!license.IsActive)
                {
                    return Ok(new LicenseValidationResult { IsValid = false, Reason = "License Key is currently inactive." });
                }

                if (string.IsNullOrEmpty(license.Department))
                {
                    return Ok(new LicenseValidationResult
                    {
                        IsValid = false,
                        Reason = "No department found."
                    });
                }

                if (license.LicenseType == "Department")
                {
                    if (string.IsNullOrEmpty(req.DepartmentId))
                    {
                        return Ok(new LicenseValidationResult { IsValid = false, Reason = "Security Policy: Department ID is required for activation." });
                    }

                    if (!string.Equals(license.DepartmentId, req.DepartmentId, StringComparison.OrdinalIgnoreCase))
                    {
                        return Ok(new LicenseValidationResult { IsValid = false, Reason = "Security Alert: This license does not belong to your department." });
                    }
                }
                else if (!string.Equals(license.Department, req.Department, StringComparison.OrdinalIgnoreCase))
                {
                    return Ok(new LicenseValidationResult
                    {
                        IsValid = false,
                        Reason = "This license key does not belong to your department."
                    });
                }

                if (license.IsActive)
                {
                    if (string.IsNullOrEmpty(license.HWID) && !string.IsNullOrEmpty(req.HWID))
                    {
                        _licenseService.AssignHwidToLicense(req.LicenseKey, req.HWID);
                        license.HWID = req.HWID;
                    }
                }

                return Ok(new LicenseValidationResult
                {
                    IsValid = true,
                    Reason = "License Key activated successfully!",
                    ExpiryDate = license.ExpiryDate,
                    IsActive = true,
                    HWID = license.HWID,
                    AssignedTo = license.Username,
                    Department = license.Department,
                    LicenseType = license.LicenseType
                });
            }
            catch (MySql.Data.MySqlClient.MySqlException ex)
            {
                return StatusCode(500, new LicenseValidationResult
                {
                    IsValid = false,
                    Reason = ex.Message
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new LicenseValidationResult
                {
                    IsValid = false,
                    Reason = ex.Message
                });
            }
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest req)
        {
            try
            {
                await _licenseService.RunRenameMigrationAsync();
                var user = _licenseService.GetUserByCredentials(req.Username, req.Password);

                if (user == null)
                {
                    return Ok(new LoginResponse
                    {
                        Success = false,
                        Message = "Invalid username or password."
                    });
                }

                // Security Policy: Strict Department Isolation using Database-Backed Machine Registration
                // EXCEPTION: 'Super' roles and users in the 'Admin' department bypass this isolation.
                bool isSuperUser = string.Equals(user.Role, "Super", StringComparison.OrdinalIgnoreCase);
                bool isAdminDept = string.Equals(user.DepartmentName, "Admin", StringComparison.OrdinalIgnoreCase);

                if (!isSuperUser && !isAdminDept && !string.IsNullOrEmpty(req.HWID))
                {
                    // Check machine registration from database
                    var machineReg = await _machineRegService.GetMachineRegistrationAsync(req.HWID);

                    if (machineReg == null)
                    {
                        // First-time login - register machine to user's department
                        await _machineRegService.RegisterMachineAsync(
                            req.HWID,
                            user.DepartmentId,
                            user.DepartmentName,
                            user.Username
                        );
                        Console.WriteLine($"[Login] Machine {req.HWID.Substring(0, 20)}... registered to {user.DepartmentName}");
                    }
                    else if (!string.Equals(machineReg.DepartmentId, user.DepartmentId, StringComparison.OrdinalIgnoreCase))
                    {
                        // Machine is registered to a different department - deny access
                        return Ok(new LoginResponse
                        {
                            Success = false,
                            Message = $"Security Access Denied: This machine is registered to {machineReg.DepartmentName} department, but your account belongs to {user.DepartmentName}.",
                            IsSecurityViolation = true,
                            Username = user.Username,
                            DepartmentName = user.DepartmentName,
                            AdminNotes = $"Security Alert: Attempted cross-department login. User {user.Username} (from {user.DepartmentName}) tried to access a machine registered to {machineReg.DepartmentName}."
                        });
                    }
                    else
                    {
                        // Machine is registered to correct department - update last used timestamp
                        await _machineRegService.UpdateLastUsedAsync(req.HWID);
                    }
                }

                // Check if user's account is active (synced with license status)
                if (!user.IsActive)
                {
                    var latestAppeal = await _licenseService.GetLatestAppealAsync(user.Username);
                    return Ok(new LoginResponse
                    {
                        Success = false,
                        Message = "Your license has been revoked. Please contact the MIS or system administrator to file an appeal.",
                        IsRevoked = true,
                        Username = user.Username,
                        LicenseKey = user.LicenseKey,
                        UserRole = user.Role,
                        AccountType = user.AccountType,
                        DepartmentName = user.DepartmentName,
                        AppealStatus = latestAppeal?.Status,
                        AdminNotes = latestAppeal?.AdminNotes
                    });
                }

                if (user.AccountType == "Individual" && !string.IsNullOrEmpty(req.HWID))
                {
                    if (string.IsNullOrEmpty(user.LastHwid))
                    {
                        _licenseService.UpdateUserHwid(user.Username, req.HWID);
                    }
                    else if (!string.Equals(user.LastHwid, req.HWID, StringComparison.OrdinalIgnoreCase))
                    {
                        return Ok(new LoginResponse
                        {
                            Success = false,
                            Message = "Security Alert: This Individual account is locked to another machine. Multi-device access requires a Department license."
                        });
                    }
                }

                return Ok(new LoginResponse
                {
                    Success = true,
                    Message = "Welcome!",
                    DepartmentId = user.DepartmentId,
                    DepartmentName = user.DepartmentName,
                    Role = user.Role,
                    DepartmentCategory = user.DepartmentCategory,
                    AccountType = user.AccountType
                });
            }
            catch (MySql.Data.MySqlClient.MySqlException ex)
            {
                return StatusCode(500, new LoginResponse
                {
                    Success = false,
                    Message = ex.Message
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new LoginResponse
                {
                    Success = false,
                    Message = ex.Message
                });
            }
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterRequest req)
        {
            try
            {
                if (_licenseService.UserExists(req.Username))
                {
                    return BadRequest(new { success = false, message = "Username already exists." });
                }

                // Security Policy: Department Isolation for Machines
                if (!string.IsNullOrEmpty(req.HWID))
                {
                    var machineReg = await _machineRegService.GetMachineRegistrationAsync(req.HWID);
                    if (machineReg != null)
                    {
                        // Use the department of the machine registration
                        bool successAuto = _licenseService.CreateUser(req.Username, req.Password, machineReg.DepartmentId);
                        if (successAuto)
                        {
                            return Ok(new { success = true, message = "Account created successfully based on workstation registration!" });
                        }
                    }
                }

                // If no HWID or automatic creation failed, we currently don't support public registration 
                // without a department link. But for now, let's allow it if license key is provided 
                // OR just block it if we want to enforce admin-only.
                // The user said "remove it", so public registration with license key is dead.
                return BadRequest(new { success = false, message = "Public registration is disabled. Please contact your department administrator." });
            }
                return BadRequest(new { success = false, message = "Failed to create account." });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        [HttpPost("admin/register-user")]
        public async Task<IActionResult> RegisterUserAdmin([FromBody] AdminRegisterRequest req)
        {
            try
            {
                // 1. Verify requester is an admin or super
                var admin = await _licenseService.GetUserByUsernameAsync(req.AdminUsername ?? "");
                if (admin == null || (admin.Role != "Super" && admin.Role != "Admin"))
                {
                    return Unauthorized(new { success = false, message = "Unauthorized access." });
                }

                // 2. Check if user already exists
                if (_licenseService.UserExists(req.Username))
                {
                    return BadRequest(new { success = false, message = "Username already exists." });
                }

                // 3. Create the user directly tied to the department
                bool success = _licenseService.CreateUser(req.Username, req.Password, req.DepartmentId);
                if (success)
                {
                    // Audit Log
                    await _licenseService.LogAuditActionAsync("Admin User Registration", req.AdminUsername ?? "Admin", req.Username, $"Dept: {req.DepartmentId}");
                    return Ok(new { success = true, message = "User registered successfully!" });
                }
                return BadRequest(new { success = false, message = "Failed to register user." });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        [HttpPost("appeal/submit")]
        public async Task<IActionResult> SubmitAppeal([FromBody] AppealRequest req)
        {
            try
            {
                await _licenseService.SubmitAppealAsync(req.Username, req.LicenseKey, req.Reason, req.AccountType);
                return Ok(new { success = true, message = "Appeal submitted successfully. Our team will review it shortly." });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        [HttpGet("admin/appeals")]
        public async Task<IActionResult> GetAppeals()
        {
            try
            {
                var appeals = await _licenseService.GetAppealsAsync();
                return Ok(appeals);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        [HttpPost("admin/appeal/resolve")]
        public async Task<IActionResult> ResolveAppeal([FromBody] AppealResolutionRequest req)
        {
            try
            {
                await _licenseService.ResolveAppealAsync(req.AppealId, req.Status, req.AdminNotes ?? "");
                return Ok(new { success = true, message = "Appeal resolved successfully." });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        [HttpGet("users")]
        public async Task<IActionResult> GetAllUsers()
        {
            var users = await _licenseService.GetAllUsersAsync();
            return Ok(users);
        }

        [HttpPut("voucher/{licenseKey}")]
        public async Task<IActionResult> UpdateVoucher(string licenseKey, [FromBody] VoucherUpdateRequest req)
        {
            try
            {
                // Verify requester is an admin or super
                var user = await _licenseService.GetUserByUsernameAsync(req.AdminUsername ?? "");
                if (user == null || (user.Role != "Super" && user.Role != "Admin"))
                {
                    return Unauthorized(new { success = false, message = "Unauthorized access." });
                }

                var success = await _licenseService.UpdateVoucherAsync(licenseKey, req);
                if (success) 
                {
                    // Audit Log
                    await _licenseService.LogAuditActionAsync("Voucher Updated", req.AdminUsername ?? "Admin", licenseKey, $"New Type: {req.LicenseType}, Dept: {req.Department}");
                    return Ok(new { success = true, message = "Voucher updated successfully." });
                }
                return BadRequest(new { success = false, message = "Failed to update voucher." });
            }
            catch (Exception ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpPut("user/{username}")]
        public async Task<IActionResult> UpdateUser(string username, [FromBody] UserUpdateRequested req)
        {
            try
            {
                // Verify requester is an admin or super
                var userCheck = await _licenseService.GetUserByUsernameAsync(req.AdminUsername ?? "");
                if (userCheck == null || (userCheck.Role != "Super" && userCheck.Role != "Admin"))
                {
                    return Unauthorized(new { success = false, message = "Unauthorized access." });
                }

                // If hardware promotion to SUPER is requested, verify requester is SUPER
                if (req.Role == "Super")
                {
                    var performer = await _licenseService.GetUserByUsernameAsync(req.AdminUsername ?? "");
                    if (performer == null || performer.Role != "Super")
                    {
                        return Unauthorized(new { success = false, message = "Only Super accounts can assign the Super role." });
                    }
                }

                var success = await _licenseService.UpdateUserAsync(username, req.AccountType, req.DepartmentId, req.Role, req.ExpiryDate);
                if (success)
                {
                    // Audit Log
                    await _licenseService.LogAuditActionAsync("User Updated", req.AdminUsername ?? "Admin", username, $"New Role: {req.Role}, DeptID: {req.DepartmentId}, Expiry: {req.ExpiryDate}");
                    return Ok(new { success = true, message = "User updated successfully." });
                }
                return BadRequest(new { success = false, message = "Failed to update user." });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        // --- Workstation Access Control Endpoints ---

        [HttpPost("workstation/request")]
        public async Task<IActionResult> SubmitWorkstationRequest([FromBody] WorkstationRegistrationRequest req)
        {
            try
            {
                var success = await _machineRegService.SubmitWorkstationRequestAsync(req);
                if (success)
                    return Ok(new { success = true, message = "Workstation registration request submitted. Please wait for admin approval." });
                return BadRequest(new { success = false, message = "Failed to submit request." });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        [HttpGet("admin/workstation-requests")]
        public async Task<IActionResult> GetWorkstationRequests([FromQuery] string adminUsername)
        {
            try
            {
                // Verify requester is an admin/super
                var user = await _licenseService.GetUserByUsernameAsync(adminUsername);
                if (user == null || (user.Role != "Super" && user.Role != "Admin"))
                    return Unauthorized(new { success = false, message = "Unauthorized access." });

                var requests = await _machineRegService.GetAllWorkstationRequestsAsync();
                return Ok(requests);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        [HttpPost("admin/workstation/resolve")]
        public async Task<IActionResult> ResolveWorkstationRequest([FromBody] WorkstationRequestResolution res)
        {
            try
            {
                // Verify requester is a Super user
                var user = await _licenseService.GetUserByUsernameAsync(res.AdminUsername ?? "");
                if (user == null || user.Role != "Super")
                    return Unauthorized(new { success = false, message = "Only Super Users can resolve workstation requests." });

                var success = await _machineRegService.ResolveWorkstationRequestAsync(res);
                if (success)
                {
                    await _licenseService.LogAuditActionAsync("Workstation Request Resolved", res.AdminUsername ?? "Admin", res.RequestId.ToString(), $"Status: {res.Status}");
                    return Ok(new { success = true, message = $"Request {res.Status.ToLower()} successfully." });
                }
                return BadRequest(new { success = false, message = "Failed to resolve request." });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        [HttpPost("admin/machines/manual-register")]
        public async Task<IActionResult> ManualRegisterMachine([FromBody] WorkstationRegistrationRequest req, [FromQuery] string adminUsername)
        {
            try
            {
                // Verify requester is a Super user
                var user = await _licenseService.GetUserByUsernameAsync(adminUsername);
                if (user == null || user.Role != "Super")
                    return Unauthorized(new { success = false, message = "Only Super Users can manually register workstations." });

                // Find DepartmentId
                var deptId = _licenseService.GetAllLicenses()
                    .FirstOrDefault(l => l.Department == req.DepartmentName)?.DepartmentId;

                if (deptId == null)
                    return BadRequest(new { success = false, message = "Department not found." });

                var success = await _machineRegService.RegisterMachineAsync(req.HWID, deptId, req.DepartmentName, adminUsername);
                if (success)
                {
                    await _licenseService.LogAuditActionAsync("Manual Machine Registration", adminUsername, req.HWID, $"Dept: {req.DepartmentName}");
                    return Ok(new { success = true, message = "Machine registered manually." });
                }
                return BadRequest(new { success = false, message = "Failed to register machine." });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        [HttpGet("settings/{username}")]
        public async Task<IActionResult> GetSettings(string username)
        {
            var settings = await _licenseService.GetUserSettingsAsync(username);
            if (settings == null) return NotFound();
            return Ok(settings);
        }

        [HttpPost("settings")]
        public async Task<IActionResult> SaveSettings([FromBody] UserSettings settings)
        {
            await _licenseService.SaveUserSettingsAsync(settings);
            return Ok(new { success = true });
        }

        [HttpGet("notifications/{username}")]
        public async Task<IActionResult> GetNotifications(string username)
        {
            var history = await _licenseService.GetNotificationHistoryAsync(username);
            return Ok(history);
        }

        [HttpPost("notifications/read/{username}")]
        public async Task<IActionResult> MarkNotificationsRead(string username)
        {
            await _licenseService.MarkNotificationsAsReadAsync(username);
            return Ok(new { success = true });
        }

        [HttpPost("notifications/add")]
        public async Task<IActionResult> AddNotification([FromBody] NotificationHistoryItem item)
        {
            await _licenseService.AddNotificationAsync(item);
            return Ok(new { success = true });
        }

        [HttpGet("machine-status")]
        public async Task<IActionResult> GetMachineStatus([FromQuery] string hwid)
        {
            if (string.IsNullOrEmpty(hwid))
                return BadRequest(new { success = false, message = "HWID is required." });

            var machine = await _machineRegService.GetMachineRegistrationAsync(hwid);
            if (machine == null)
            {
                return Ok(new { registered = false });
            }

            return Ok(new { 
                registered = true,
                departmentName = machine.DepartmentName
            });
        }

        // Machine Registration Admin Endpoints
        [HttpGet("admin/machines")]
        public async Task<IActionResult> GetMachineRegistrations()
        {
            try
            {
                var machines = await _machineRegService.GetAllRegistrationsAsync();
                return Ok(machines);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        [HttpPost("admin/machines/reset")]
        public async Task<IActionResult> ResetMachineRegistration([FromBody] MachineResetRequest req)
        {
            try
            {
                // Verify requester is a Super user
                var user = await _licenseService.GetUserByUsernameAsync(req.AdminUsername ?? "");
                if (user == null || user.Role != "Super")
                    return Unauthorized(new { success = false, message = "Only Super Users can reset workstation registrations." });

                // Perform reset with cooldown check
                var result = await _machineRegService.ResetMachineAsync(req.HWID, req.AdminUsername ?? "Admin", req.Reason);
                
                if (result.Success)
                {
                    // Audit Log
                    await _licenseService.LogAuditActionAsync("Machine Reset", req.AdminUsername ?? "Admin", req.HWID, req.Reason);
                    return Ok(result);
                }
                else
                {
                    return BadRequest(result);
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, new MachineResetResponse 
                { 
                    Success = false, 
                    Message = $"Failed to reset machine: {ex.Message}" 
                });
            }
        }
    }
}