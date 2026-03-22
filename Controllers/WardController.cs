using Microsoft.AspNetCore.Mvc;
using LicenseApi.Models;
using LicenseApi.Services;
using System.Threading.Tasks;

namespace LicenseApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class WardController : ControllerBase
    {
        private readonly WardService _wardService;

        public WardController(WardService wardService)
        {
            _wardService = wardService;
        }

        [HttpGet("{departmentId}")]
        public async Task<IActionResult> GetWards(string departmentId)
        {
            var wards = await _wardService.GetAllWardsAsync(departmentId);
            return Ok(wards);
        }

        [HttpPost("bed/{bedId}/status")]
        public async Task<IActionResult> UpdateBedStatus(int bedId, [FromBody] BedUpdateModel model)
        {
            var success = await _wardService.UpdateBedStatusAsync(bedId, model.Status, model.PatientName, model.PatientId);
            if (success) return Ok(new { message = "Bed status updated" });
            return StatusCode(500, "Failed to update bed status");
        }
    }

    public class BedUpdateModel
    {
        public string Status { get; set; } = null!;
        public string? PatientName { get; set; }
        public string? PatientId { get; set; }
    }
}
