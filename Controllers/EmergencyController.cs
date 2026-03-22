using Microsoft.AspNetCore.Mvc;
using LicenseApi.Models;
using LicenseApi.Services;
using System.Threading.Tasks;

namespace LicenseApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class EmergencyController : ControllerBase
    {
        private readonly EmergencyService _emergencyService;

        public EmergencyController(EmergencyService emergencyService)
        {
            _emergencyService = emergencyService;
        }

        [HttpGet("codes")]
        public async Task<IActionResult> GetCodes()
        {
            var codes = await _emergencyService.GetCodesAsync();
            return Ok(codes);
        }

        [HttpGet("active")]
        public async Task<IActionResult> GetActiveAlert()
        {
            var alert = await _emergencyService.GetCurrentActiveAlertAsync();
            return Ok(alert);
        }

        [HttpPost("trigger")]
        public async Task<IActionResult> Trigger([FromBody] TriggerRequest req)
        {
            var success = await _emergencyService.TriggerCodeAsync(req.CodeId, req.Location, req.Username, req.IsDrill);
            if (success) return Ok(new { message = "Alert broadcasted" });
            return StatusCode(500, "Broadcast failed");
        }

        [HttpPost("clear")]
        public async Task<IActionResult> Clear()
        {
            var success = await _emergencyService.ClearActiveAlertAsync();
            if (success) return Ok(new { message = "Alert cleared" });
            return StatusCode(500, "Clear failed");
        }

        public class TriggerRequest
        {
            public int CodeId { get; set; }
            public string Location { get; set; } = null!;
            public string Username { get; set; } = null!;
            public bool IsDrill { get; set; }
        }
    }
}
