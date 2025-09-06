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

        // create a new license key
        [HttpPost("generate")]
        public IActionResult Generate([FromBody] LicenseRequest req)
        {
            if (string.IsNullOrEmpty(req.Department))
                return BadRequest("Department is required.");


            DateTime expiry = req.ExpiryDate ?? new DateTime(9999, 12, 31, 23, 59, 59);

            string licenseKey = _licenseService.GenerateLicenseKey();
            _licenseService.SaveLicenseToDB(licenseKey, req.Username, req.Department, expiry);

            return Ok(new { licenseKey });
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
                    hwid = l.HWID
                });

            return Ok(items);
        }

        // update status base on toggle
        [HttpPost("update-status")]
        public IActionResult UpdateStatus([FromBody] LicenseStatusUpdate req)
        {
            bool success = _licenseService.UpdateLicenseStatus(req.LicenseKey, req.IsActive);
            if (success)
                return Ok(new { message = "Status updated" });
            return BadRequest(new { message = "Failed to update status" });
        }

        [HttpPost("validate")]
        public IActionResult ValidateLicense([FromBody] LicenseValidationRequest req)
        {
            // check 1: License key required
            if (string.IsNullOrEmpty(req.LicenseKey))
            {
                return Ok(new LicenseValidationResult { IsValid = false, Reason = "License Key is required." });
            }

            // check 2: Find license
            var license = _licenseService.GetLicenseByKey(req.LicenseKey);

            // check 3: License exists
            if (license == null)
            {
                return Ok(new LicenseValidationResult { IsValid = false, Reason = "License Key not found." });
            }

            // check 4: Active status
            if (!license.IsActive)
            {
                return Ok(new LicenseValidationResult { IsValid = false, Reason = "License Key is currently inactive." });
            }

            // check 5: HWID binding (if enforced)
            if (!string.IsNullOrEmpty(license.HWID) &&
                !string.Equals(license.HWID, req.HWID, StringComparison.OrdinalIgnoreCase))
            {
                return Ok(new LicenseValidationResult { IsValid = false, Reason = "License Key is registered to another machine." });
            }

            // check 6: Expiration
            if (license.ExpiryDate < DateTime.UtcNow)
            {
                return Ok(new LicenseValidationResult { IsValid = false, Reason = "License Key is expired." });
            }

            // ✅ check 7: Department validation
            if (!string.IsNullOrEmpty(req.DepartmentId) &&
                !string.Equals(license.DepartmentId, req.DepartmentId, StringComparison.OrdinalIgnoreCase))
            {
                return Ok(new LicenseValidationResult
                {
                    IsValid = false,
                    Reason = $"Department mismatch. License is assigned to Department {license.DepartmentId}."
                });
            }

            // success
            return Ok(new LicenseValidationResult
            {
                IsValid = true,
                Reason = "License is valid.",
                ExpiryDate = license.ExpiryDate,
                HWID = license.HWID,
                AssignedTo = license.Username,
                IsActive = license.IsActive,
                DepartmentId = license.DepartmentId
            });
        }


        [HttpPost("activate")]
        public IActionResult ActivateLicense([FromBody] LicenseValidationRequest req)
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
                Department = license.Department
            });
        }
    }
}