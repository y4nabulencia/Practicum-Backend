using Microsoft.AspNetCore.Mvc;
using LicenseApi.Models;
using LicenseApi.Services;

namespace LicenseApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class JobsController : ControllerBase
    {
        private readonly JobService _jobService;

        public JobsController(JobService jobService)
        {
            _jobService = jobService;
        }

        [HttpGet("{departmentId}")]
        public async Task<IActionResult> GetJobs(string departmentId)
        {
            var jobs = await _jobService.GetJobsByDepartmentAsync(departmentId);
            return Ok(jobs);
        }

        [HttpPost]
        public async Task<IActionResult> CreateJob([FromBody] JobEntry job)
        {
            if (string.IsNullOrEmpty(job.Title) || string.IsNullOrEmpty(job.DepartmentId))
            {
                return BadRequest("Title and DepartmentId are required.");
            }

            var success = await _jobService.CreateJobAsync(job);
            if (success) return Ok(new { message = "Job created successfully" });
            return StatusCode(500, "Failed to create job");
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteJob(int id)
        {
            var success = await _jobService.DeleteJobAsync(id);
            if (success) return Ok(new { message = "Job deleted successfully" });
            return NotFound("Job not found or deletion failed");
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateJob(int id, [FromBody] JobEntry job)
        {
            if (id != job.JobId)
            {
                return BadRequest("ID mismatch");
            }

            if (string.IsNullOrEmpty(job.Title))
            {
                return BadRequest("Title is required.");
            }

            var success = await _jobService.UpdateJobAsync(job);
            if (success) return Ok(new { message = "Job updated successfully" });
            return NotFound("Job not found or update failed");
        }

        [HttpPost("{id}/cancel")]
        public async Task<IActionResult> CancelJob(int id, [FromQuery] string username)
        {
            if (string.IsNullOrEmpty(username))
            {
                return BadRequest("Username is required.");
            }

            var success = await _jobService.CancelJobAsync(id, username);
            if (success) return Ok(new { message = "Job cancelled successfully" });
            return NotFound("Job not found or cancellation failed");
        }

        [HttpGet("departments")]
        public async Task<IActionResult> GetDepartments()
        {
            var departments = await _jobService.GetAllDepartmentsAsync();
            return Ok(departments);
        }

        [HttpPost("departments")]
        public async Task<IActionResult> CreateDepartment([FromBody] Department dept)
        {
            if (string.IsNullOrEmpty(dept.DepartmentId) || string.IsNullOrEmpty(dept.DepartmentName))
            {
                return BadRequest("DepartmentId and DepartmentName are required.");
            }

            var success = await _jobService.CreateDepartmentAsync(dept);
            if (success) return Ok(new { message = "Department created successfully" });
            return StatusCode(500, "Failed to create department");
        }

        [HttpDelete("departments/{id}")]
        public async Task<IActionResult> DeleteDepartment(string id)
        {
            var success = await _jobService.DeleteDepartmentAsync(id);
            if (success) return Ok(new { message = "Department deleted successfully" });
            return NotFound("Department not found or deletion failed");
        }
    }
}
