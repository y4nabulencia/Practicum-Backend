using MySql.Data.MySqlClient;
using LicenseApi.Models;
using Microsoft.AspNetCore.SignalR;

namespace LicenseApi.Services
{
    public class JobService
    {
        private readonly string _connectionString;
        private readonly IHubContext<Hubs.NotificationHub> _hubContext;

        public JobService(IConfiguration configuration, IHubContext<Hubs.NotificationHub> hubContext)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection") 
                ?? "server=localhost;userid=root;password=;database=timetable_system";
            _hubContext = hubContext;
        }

        public async Task<List<JobEntry>> GetJobsByDepartmentAsync(string departmentId)
        {
            var jobs = new List<JobEntry>();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = "SELECT Id, Title, Description, StartDate, EndDate, IssueDate, BackColorHex, Status, DepartmentId FROM jobs WHERE DepartmentId = @deptId";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@deptId", departmentId);
 
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                jobs.Add(new JobEntry
                {
                    JobId = Convert.ToInt32(reader["Id"]),
                    Title = reader["Title"]?.ToString() ?? string.Empty,
                    Description = reader["Description"]?.ToString() ?? string.Empty,
                    StartDate = Convert.ToDateTime(reader["StartDate"]),
                    EndDate = Convert.ToDateTime(reader["EndDate"]),
                    IssueDate = Convert.ToDateTime(reader["IssueDate"]),
                    BackColorHex = reader["BackColorHex"]?.ToString() ?? string.Empty,
                    Status = reader["Status"]?.ToString() ?? string.Empty,
                    DepartmentId = reader["DepartmentId"]?.ToString() ?? string.Empty
                });
            }
            return jobs;
        }

        public async Task<bool> CreateJobAsync(JobEntry job)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            // Auto-calculate status based on dates
            var today = DateTime.Today;
            if (job.StartDate.Date > today)
            {
                job.Status = "Upcoming";
            }
            else if (job.EndDate.Date < today)
            {
                job.Status = "Completed";
            }
            else
            {
                job.Status = "Ongoing";
            }

            string query = @"INSERT INTO jobs (Title, Description, StartDate, EndDate, IssueDate, BackColorHex, Status, DepartmentId) 
                            VALUES (@Title, @Description, @StartDate, @EndDate, @IssueDate, @BackColorHex, @Status, @DepartmentId)";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Title", job.Title);
            cmd.Parameters.AddWithValue("@Description", job.Description);
            cmd.Parameters.AddWithValue("@StartDate", job.StartDate);
            cmd.Parameters.AddWithValue("@EndDate", job.EndDate);
            cmd.Parameters.AddWithValue("@IssueDate", DateTime.Now);
            cmd.Parameters.AddWithValue("@BackColorHex", job.BackColorHex);
            cmd.Parameters.AddWithValue("@Status", job.Status);
            cmd.Parameters.AddWithValue("@DepartmentId", job.DepartmentId);

            bool success = await cmd.ExecuteNonQueryAsync() > 0;
            if (success)
            {
                await _hubContext.Clients.Group(job.DepartmentId).SendAsync("ReceiveNotification", new 
                {
                    Title = "New Project Added",
                    Message = $"A new project '{job.Title}' has been assigned to your department.",
                    Type = "info"
                });
            }
            return success;
        }

        public async Task<bool> DeleteJobAsync(int jobId)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = "DELETE FROM jobs WHERE Id = @Id";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Id", jobId);

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        public async Task<bool> UpdateJobAsync(JobEntry job)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            // Auto-calculate status based on dates on update as well
            var today = DateTime.Today;
            if (job.StartDate.Date > today)
            {
                job.Status = "Upcoming";
            }
            else if (job.EndDate.Date < today)
            {
                job.Status = "Completed";
            }
            else
            {
                job.Status = "Ongoing";
            }

            string query = @"UPDATE jobs SET 
                            Title = @Title, 
                            Description = @Description, 
                            StartDate = @StartDate, 
                            EndDate = @EndDate, 
                            BackColorHex = @BackColorHex, 
                            Status = @Status 
                            WHERE Id = @Id";
            
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Title", job.Title);
            cmd.Parameters.AddWithValue("@Description", job.Description);
            cmd.Parameters.AddWithValue("@StartDate", job.StartDate);
            cmd.Parameters.AddWithValue("@EndDate", job.EndDate);
            cmd.Parameters.AddWithValue("@BackColorHex", job.BackColorHex);
            cmd.Parameters.AddWithValue("@Status", job.Status);
            cmd.Parameters.AddWithValue("@Id", job.JobId);

            return await cmd.ExecuteNonQueryAsync() > 0;
        }

        public async Task<List<Department>> GetAllDepartmentsAsync()
        {
            var departments = new List<Department>();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = "SELECT DepartmentId, DepartmentName FROM departments";
            using var cmd = new MySqlCommand(query, conn);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                departments.Add(new Department
                {
                    DepartmentId = reader["DepartmentId"]?.ToString() ?? string.Empty,
                    DepartmentName = reader["DepartmentName"]?.ToString() ?? string.Empty
                });
            }
            return departments;
        }
    }
}
