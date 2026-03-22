using Microsoft.AspNetCore.Mvc;
using LicenseApi.Models;
using LicenseApi.Services;

namespace LicenseApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class MaintenanceController : ControllerBase
    {
        private readonly ConfigurationService _configService;

        public MaintenanceController(ConfigurationService configService)
        {
            _configService = configService;
        }

        [HttpGet("status")]
        public async Task<IActionResult> GetMaintenanceStatus()
        {
            var status = await _configService.GetMaintenanceStatus();
            if (status == null)
            {
                return Ok(new { isEnabled = false, message = "", allowAdminBypass = true });
            }

            return Ok(new
            {
                isEnabled = status.IsEnabled,
                message = status.Message,
                allowAdminBypass = status.AllowAdminBypass,
                scheduledStart = status.ScheduledStart,
                scheduledEnd = status.ScheduledEnd
            });
        }

        [HttpPost("enable")]
        public async Task<IActionResult> EnableMaintenance([FromBody] MaintenanceRequest request)
        {
            // TODO: Add role check - only Super Admin should be able to do this
            // For now, we'll accept any request
            var username = Request.Headers["X-Username"].FirstOrDefault() ?? "System";

            var success = await _configService.SetMaintenanceMode(true, request.Message, username, request.ScheduledEnd);

            if (success)
            {
                return Ok(new { success = true, message = "Maintenance mode enabled successfully." });
            }

            return StatusCode(500, new { success = false, message = "Failed to enable maintenance mode." });
        }

        [HttpPost("disable")]
        public async Task<IActionResult> DisableMaintenance()
        {
            var username = Request.Headers["X-Username"].FirstOrDefault() ?? "System";

            var success = await _configService.SetMaintenanceMode(false, "", username);

            if (success)
            {
                return Ok(new { success = true, message = "Maintenance mode disabled successfully." });
            }

            return StatusCode(500, new { success = false, message = "Failed to disable maintenance mode." });
        }

        [HttpPost("schedule")]
        public async Task<IActionResult> ScheduleMaintenance([FromBody] MaintenanceRequest request)
        {
            // TODO: Implement scheduled maintenance
            // This would require a background service to activate maintenance at the scheduled time
            return Ok(new { success = true, message = "Scheduled maintenance feature coming soon." });
        }

        [HttpGet("bypass")]
        public async Task<IActionResult> CheckBypassAccess()
        {
            // Check if user is Super Admin
            var role = Request.Headers["X-Role"].FirstOrDefault();
            
            if (role == "Super")
            {
                return Ok(new { canBypass = true });
            }

            return Ok(new { canBypass = false });
        }
    }
}
