using Microsoft.AspNetCore.Mvc;
using LicenseApi.Services;
using LicenseApi.Models;

namespace LicenseApi.Controllers
{
    public partial class LicenseController
    {
        // Audit Log Endpoints
        [HttpGet("admin/audit-logs")]
        public async Task<IActionResult> GetAuditLogs(
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] string? action = null,
            [FromQuery] string? performer = null,
            [FromQuery] string? target = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50,
            [FromQuery] string? adminUsername = null)
        {
            try
            {
                // Verify Super role
                if (string.IsNullOrWhiteSpace(adminUsername))
                {
                    return Unauthorized(new { success = false, message = "Admin username required." });
                }

                var user = await _licenseService.GetUserByUsernameAsync(adminUsername);
                if (user == null || user.Role?.ToLower() != "super")
                {
                    return Unauthorized(new { success = false, message = "Only Super accounts can view audit logs." });
                }

                var logs = await _licenseService.GetFilteredAuditLogsAsync(
                    startDate, endDate, action, performer, target, page, pageSize);
                
                var totalCount = await _licenseService.GetAuditLogCountAsync(
                    startDate, endDate, action, performer, target);

                return Ok(new 
                { 
                    logs, 
                    totalCount, 
                    page, 
                    pageSize,
                    totalPages = (int)Math.Ceiling((double)totalCount / pageSize)
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        [HttpGet("admin/audit-logs/export")]
        public async Task<IActionResult> ExportAuditLogs(
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] string? action = null,
            [FromQuery] string? performer = null,
            [FromQuery] string? target = null,
            [FromQuery] string? adminUsername = null)
        {
            try
            {
                // Verify Super role
                if (string.IsNullOrWhiteSpace(adminUsername))
                {
                    return Unauthorized(new { success = false, message = "Admin username required." });
                }

                var user = await _licenseService.GetUserByUsernameAsync(adminUsername);
                if (user == null || user.Role?.ToLower() != "super")
                {
                    return Unauthorized(new { success = false, message = "Only Super accounts can export audit logs." });
                }

                // Get all matching logs (no pagination for export)
                var logs = await _licenseService.GetFilteredAuditLogsAsync(
                    startDate, endDate, action, performer, target, 1, 10000);

                var csv = _licenseService.GenerateAuditCSV(logs);
                var bytes = System.Text.Encoding.UTF8.GetBytes(csv);
                var fileName = $"audit_logs_{DateTime.Now:yyyyMMdd_HHmmss}.csv";

                return File(bytes, "text/csv", fileName);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }
    }
}
