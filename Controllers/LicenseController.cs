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

    public class LicenseController : ControllerBase
    {
        private readonly LicenseService _licenseService;

        public LicenseController(LicenseService licenseService)
        {
            _licenseService = licenseService;
        }

        [HttpPost("generate")]
        public async Task<IActionResult> Generate([FromBody] LicenseRequest req)
        {
            if (string.IsNullOrEmpty(req.Department))
                return BadRequest("Department is required.");


            DateTime expiry = req.ExpiryDate ?? new DateTime(9999, 12, 31, 23, 59, 59);

            string licenseKey = _licenseService.GenerateLicenseKey();
            await _licenseService.SaveLicenseToDBAsync(licenseKey, req.Username, req.Department, expiry, req.LicenseType);

            return Ok(new { licenseKey });
        }

        [HttpPost("admin/login")]
        public IActionResult AdminLogin([FromBody] AdminLoginRequest req)
        {
            // Special hardcoded secret for the admin portal
            // In production, this would be in appsettings.json or a vault
            const string SECURE_ADMIN_KEY = "FMESD-ADMIN-2026-X9";

            if (req.SecretKey == SECURE_ADMIN_KEY)
            {
                return Ok(new { success = true, role = "SuperAdmin", message = "Access Granted" });
            }

            return Unauthorized(new { success = false, message = "Invalid Administration Secret" });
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

        // pull out all the data
        [HttpGet("all")]
        public IActionResult GetAll()
        {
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

        [HttpGet("my-license/{username}")]
        public async Task<IActionResult> GetMyLicense(string username)
        {
            var license = await _licenseService.GetLicenseByUsernameAsync(username);
            if (license == null) return NotFound("License not found for this user.");
            return Ok(license);
        }

        // update status base on toggle
        [HttpPost("update-status")]
        public async Task<IActionResult> UpdateStatus([FromBody] LicenseStatusUpdate req)
        {
            bool success = await _licenseService.UpdateLicenseStatusAsync(req.LicenseKey, req.IsActive);
            if (success)
                return Ok(new { message = "Status updated" });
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

                if (!string.IsNullOrEmpty(req.DepartmentId) &&
                    !string.Equals(license.DepartmentId, req.DepartmentId, StringComparison.OrdinalIgnoreCase))
                {
                    return Ok(new LicenseValidationResult
                    {
                        IsValid = false,
                        Reason = $"Department mismatch. License is assigned to Department {license.DepartmentId}."
                    });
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

                if (!string.Equals(license.Department, req.Department, StringComparison.OrdinalIgnoreCase))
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
        public IActionResult Login([FromBody] LoginRequest req)
        {
            try
            {
                var user = _licenseService.GetUserByCredentials(req.Username, req.Password);

                if (user == null)
                {
                    return Ok(new LoginResponse
                    {
                        Success = false,
                        Message = "Invalid username or password."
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
                            Message = "Security Alert: This Individual account is locked to another machine. Multi-device access requires a Corporate license."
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
        public IActionResult Register([FromBody] RegisterRequest req)
        {
            try
            {
                if (_licenseService.UserExists(req.Username))
                {
                    return BadRequest(new { success = false, message = "Username already exists." });
                }

                bool success = _licenseService.CreateUser(req.Username, req.Password, req.LicenseKey);
                if (success)
                {
                    return Ok(new { success = true, message = "Account created successfully!" });
                }
                return BadRequest(new { success = false, message = "Failed to create account." });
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

        [HttpPut("user/{username}")]
        public async Task<IActionResult> UpdateUser(string username, [FromBody] UserUpdateRequested req)
        {
            var success = await _licenseService.UpdateUserAsync(username, req.AccountType, req.DepartmentId, req.Role);
            if (success) return Ok(new { success = true, message = "User updated successfully." });
            return BadRequest(new { success = false, message = "Failed to update user." });
        }
    }
}