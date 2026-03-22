using Microsoft.AspNetCore.Mvc;
using LicenseApi.Models;
using LicenseApi.Services;
using System.Threading.Tasks;

namespace LicenseApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class RosterController : ControllerBase
    {
        private readonly RosterService _rosterService;

        public RosterController(RosterService rosterService)
        {
            _rosterService = rosterService;
        }

        [HttpGet("staff/{departmentId}")]
        public async Task<IActionResult> GetStaff(string departmentId)
        {
            var staff = await _rosterService.GetStaffAsync(departmentId);
            return Ok(staff);
        }

        [HttpPost("staff")]
        public async Task<IActionResult> AddStaff([FromBody] StaffMember member)
        {
            var success = await _rosterService.AddStaffAsync(member);
            if (success) return Ok(new { message = "Staff member added" });
            return StatusCode(500, "Failed to add staff member");
        }

        [HttpGet("{departmentId}")]
        public async Task<IActionResult> GetRoster(string departmentId, [FromQuery] DateTime start, [FromQuery] DateTime end)
        {
            var roster = await _rosterService.GetRosterAsync(departmentId, start, end);
            return Ok(roster);
        }

        [HttpPost]
        public async Task<IActionResult> AddRosterEntry([FromBody] RosterEntry entry)
        {
            var success = await _rosterService.AddRosterEntryAsync(entry);
            if (success) return Ok(new { message = "Roster entry added" });
            return StatusCode(500, "Failed to add roster entry");
        }
    }
}
