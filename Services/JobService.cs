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

        public async Task RunHMSMigrationAsync()
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string[] columns = {
                "Location VARCHAR(512) NULL",
                "Priority VARCHAR(50) NULL",
                "RequestedByDeptId VARCHAR(255) NULL",
                "RequestedByUsername VARCHAR(255) NULL",
                "AssignedToUsername VARCHAR(255) NULL",
                "CancelledBy VARCHAR(255) NULL",
                "CancelledAt DATETIME NULL"
            };

            foreach (var col in columns)
            {
                try
                {
                    string addColQuery = $"ALTER TABLE jobs ADD COLUMN {col}";
                    using var cmd = new MySqlCommand(addColQuery, conn);
                    await cmd.ExecuteNonQueryAsync();
                }
                catch { /* Column likely exists */ }
            }
        }

        private string CalculateStatus(DateTime startDate, DateTime endDate)
        {
            var today = DateTime.Today;
            if (startDate.Date > today)
            {
                return "Upcoming";
            }
            else if (endDate.Date < today)
            {
                return "Completed";
            }
            else
            {
                return "Ongoing";
            }
        }

        public async Task SyncJobStatusesAsync()
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            // Fetch all jobs to check their status
            string selectQuery = "SELECT Id, StartDate, EndDate, Status FROM jobs";
            var updates = new List<(int Id, string NewStatus)>();

            using (var cmd = new MySqlCommand(selectQuery, conn))
            using (var reader = await cmd.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    int id = Convert.ToInt32(reader["Id"]);
                    DateTime start = Convert.ToDateTime(reader["StartDate"]);
                    DateTime end = Convert.ToDateTime(reader["EndDate"]);
                    string currentStatus = reader["Status"]?.ToString() ?? string.Empty;

                    // If manually cancelled, do NOT auto-update status based on dates
                    if (currentStatus == "Cancelled") continue;

                    string correctStatus = CalculateStatus(start, end);
                    if (currentStatus != correctStatus)
                    {
                        updates.Add((id, correctStatus));
                    }
                }
            }

            // Apply updates
            foreach (var update in updates)
            {
                string updateQuery = "UPDATE jobs SET Status = @Status WHERE Id = @Id";
                using var updateCmd = new MySqlCommand(updateQuery, conn);
                updateCmd.Parameters.AddWithValue("@Status", update.NewStatus);
                updateCmd.Parameters.AddWithValue("@Id", update.Id);
                await updateCmd.ExecuteNonQueryAsync();
            }
        }

        public async Task<List<JobEntry>> GetJobsByDepartmentAsync(string departmentId)
        {
            await RunHMSMigrationAsync();
            // Sync statuses in background or before fetching to ensure UI accuracy
            await SyncJobStatusesAsync();

            var jobs = new List<JobEntry>();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = @"SELECT j.Id, j.Title, j.Description, j.StartDate, j.EndDate, j.IssueDate, j.BackColorHex, j.Status, j.DepartmentId, d.DepartmentName,
                            j.Location, j.Priority, j.RequestedByDeptId, j.RequestedByUsername, j.AssignedToUsername,
                            j.CancelledBy, j.CancelledAt
                            FROM jobs j 
                            LEFT JOIN departments d ON j.DepartmentId = d.DepartmentId 
                            WHERE j.DepartmentId = @deptId OR j.RequestedByDeptId = @deptId";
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
                    Status = CalculateStatus(Convert.ToDateTime(reader["StartDate"]), Convert.ToDateTime(reader["EndDate"])),
                    DepartmentId = reader["DepartmentId"]?.ToString() ?? string.Empty,
                    DepartmentName = reader["DepartmentName"]?.ToString() ?? "Unknown",
                    Location = reader["Location"]?.ToString(),
                    Priority = reader["Priority"]?.ToString(),
                    RequestedByDeptId = reader["RequestedByDeptId"]?.ToString(),
                    RequestedByUsername = reader["RequestedByUsername"]?.ToString(),
                    AssignedToUsername = reader["AssignedToUsername"]?.ToString(),
                    CancelledBy = reader["CancelledBy"]?.ToString(),
                    CancelledAt = reader["CancelledAt"] == DBNull.Value ? null : (DateTime?)Convert.ToDateTime(reader["CancelledAt"])
                });
            }
            return jobs;
        }

        public async Task<int> BatchCreateJobsAsync(List<JobEntry> jobs)
        {
            if (jobs == null || jobs.Count == 0) return 0;

            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            int count = 0;
            // Split into chunks of 100 to avoid overly large packets
            for (int i = 0; i < jobs.Count; i += 100)
            {
                var chunk = jobs.Skip(i).Take(100).ToList();
                var queryBuilder = new System.Text.StringBuilder();
                queryBuilder.Append("INSERT INTO jobs (Title, Description, StartDate, EndDate, IssueDate, BackColorHex, Status, DepartmentId, Location, Priority, RequestedByDeptId, RequestedByUsername, AssignedToUsername) VALUES ");

                using var cmd = new MySqlCommand();
                cmd.Connection = conn;

                for (int j = 0; j < chunk.Count; j++)
                {
                    var job = chunk[j];
                    job.Status = CalculateStatus(job.StartDate, job.EndDate);

                    queryBuilder.Append($"(@Title{i+j}, @Desc{i+j}, @Start{i+j}, @End{i+j}, @Issue{i+j}, @Color{i+j}, @Status{i+j}, @Dept{i+j}, @Loc{i+j}, @Prio{i+j}, @ReqDept{i+j}, @ReqUser{i+j}, @AsgnUser{i+j})");
                    if (j < chunk.Count - 1) queryBuilder.Append(", ");

                    cmd.Parameters.AddWithValue($"@Title{i+j}", job.Title);
                    cmd.Parameters.AddWithValue($"@Desc{i+j}", job.Description);
                    cmd.Parameters.AddWithValue($"@Start{i+j}", job.StartDate);
                    cmd.Parameters.AddWithValue($"@End{i+j}", job.EndDate);
                    cmd.Parameters.AddWithValue($"@Issue{i+j}", DateTime.Now);
                    cmd.Parameters.AddWithValue($"@Color{i+j}", job.BackColorHex);
                    cmd.Parameters.AddWithValue($"@Status{i+j}", job.Status);
                    cmd.Parameters.AddWithValue($"@Dept{i+j}", job.DepartmentId);
                    cmd.Parameters.AddWithValue($"@Loc{i+j}", (object?)job.Location ?? DBNull.Value);
                    cmd.Parameters.AddWithValue($"@Prio{i+j}", (object?)job.Priority ?? DBNull.Value);
                    cmd.Parameters.AddWithValue($"@ReqDept{i+j}", (object?)job.RequestedByDeptId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue($"@ReqUser{i+j}", (object?)job.RequestedByUsername ?? DBNull.Value);
                    cmd.Parameters.AddWithValue($"@AsgnUser{i+j}", (object?)job.AssignedToUsername ?? DBNull.Value);
                }

                cmd.CommandText = queryBuilder.ToString();
                count += await cmd.ExecuteNonQueryAsync();
            }

            if (count > 0)
            {
                await _hubContext.Clients.All.SendAsync("JobsRefreshed");
                await _hubContext.Clients.All.SendAsync("AdminDataRefreshed");
            }

            return count;
        }

        public async Task<bool> CreateJobAsync(JobEntry job)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            // Auto-calculate status based on dates
            job.Status = CalculateStatus(job.StartDate, job.EndDate);

            string query = @"INSERT INTO jobs (Title, Description, StartDate, EndDate, IssueDate, BackColorHex, Status, DepartmentId, Location, Priority, RequestedByDeptId, RequestedByUsername, AssignedToUsername) 
                            VALUES (@Title, @Description, @StartDate, @EndDate, @IssueDate, @BackColorHex, @Status, @DepartmentId, @Location, @Priority, @RequestedByDeptId, @RequestedByUsername, @AssignedToUsername)";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Title", job.Title);
            cmd.Parameters.AddWithValue("@Description", job.Description);
            cmd.Parameters.AddWithValue("@StartDate", job.StartDate);
            cmd.Parameters.AddWithValue("@EndDate", job.EndDate);
            cmd.Parameters.AddWithValue("@IssueDate", DateTime.Now);
            cmd.Parameters.AddWithValue("@BackColorHex", job.BackColorHex);
            cmd.Parameters.AddWithValue("@Status", job.Status);
            cmd.Parameters.AddWithValue("@DepartmentId", job.DepartmentId);
            cmd.Parameters.AddWithValue("@Location", (object?)job.Location ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Priority", (object?)job.Priority ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@RequestedByDeptId", (object?)job.RequestedByDeptId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@RequestedByUsername", (object?)job.RequestedByUsername ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@AssignedToUsername", (object?)job.AssignedToUsername ?? DBNull.Value);

            bool success = await cmd.ExecuteNonQueryAsync() > 0;
            if (success)
            {
                await _hubContext.Clients.Group(job.DepartmentId).SendAsync("ReceiveNotification", new 
                {
                    Title = job.Priority == "Emergency" ? "🚨 EMERGENCY REQUEST" : "New Service Request",
                    Message = $"{job.RequestedByUsername} from {job.DepartmentName} requested: {job.Title} at {job.Location}",
                    Type = job.Priority == "Emergency" ? "error" : "info",
                    Priority = job.Priority ?? "Routine",
                    Location = job.Location,
                    JobId = job.JobId
                });

                // Signal the department group to refresh their jobs list
                await _hubContext.Clients.Group(job.DepartmentId).SendAsync("JobsRefreshed");
                
                // Signal admins to refresh their data (if they are watching jobs)
                await _hubContext.Clients.All.SendAsync("AdminDataRefreshed");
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

            bool success = await cmd.ExecuteNonQueryAsync() > 0;
            if (success)
            {
                // Signal all to refresh (since we don't know the department without a query)
                // In a production app, you'd fetch the deptId first or pass it in.
                await _hubContext.Clients.All.SendAsync("JobsRefreshed");
                await _hubContext.Clients.All.SendAsync("AdminDataRefreshed");
            }
            return success;
        }

        public async Task<bool> UpdateJobAsync(JobEntry job)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            // Auto-calculate status based on dates on update as well
            job.Status = CalculateStatus(job.StartDate, job.EndDate);

            string query = @"UPDATE jobs SET 
                            Title = @Title, 
                            Description = @Description, 
                            StartDate = @StartDate, 
                            EndDate = @EndDate, 
                            BackColorHex = @BackColorHex, 
                            Status = @Status,
                            Location = @Location,
                            Priority = @Priority,
                            RequestedByDeptId = @RequestedByDeptId,
                            RequestedByUsername = @RequestedByUsername,
                            AssignedToUsername = @AssignedToUsername
                            WHERE Id = @Id";
            
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Title", job.Title);
            cmd.Parameters.AddWithValue("@Description", job.Description);
            cmd.Parameters.AddWithValue("@StartDate", job.StartDate);
            cmd.Parameters.AddWithValue("@EndDate", job.EndDate);
            cmd.Parameters.AddWithValue("@BackColorHex", job.BackColorHex);
            cmd.Parameters.AddWithValue("@Status", job.Status);
            cmd.Parameters.AddWithValue("@Location", (object?)job.Location ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Priority", (object?)job.Priority ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@RequestedByDeptId", (object?)job.RequestedByDeptId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@RequestedByUsername", (object?)job.RequestedByUsername ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@AssignedToUsername", (object?)job.AssignedToUsername ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Id", job.JobId);

            bool success = await cmd.ExecuteNonQueryAsync() > 0;
            if (success)
            {
                // Signal all to refresh
                await _hubContext.Clients.All.SendAsync("JobsRefreshed");
                await _hubContext.Clients.All.SendAsync("AdminDataRefreshed");
            }
            return success;
        }

        public async Task<List<Department>> GetAllDepartmentsAsync()
        {
            var departments = new List<Department>();
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = "SELECT DepartmentId, DepartmentName, Category FROM departments " +
                           "WHERE LOWER(DepartmentName) NOT LIKE '%global%'";
            using var cmd = new MySqlCommand(query, conn);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                departments.Add(new Department
                {
                    DepartmentId = reader["DepartmentId"]?.ToString() ?? string.Empty,
                    DepartmentName = reader["DepartmentName"]?.ToString() ?? string.Empty,
                    Category = reader["Category"]?.ToString()
                });
            }
            return departments;
        }

        public async Task<bool> CreateDepartmentAsync(Department dept)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = "INSERT INTO departments (DepartmentId, DepartmentName, Category) VALUES (@Id, @Name, @Cat)";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Id", dept.DepartmentId);
            cmd.Parameters.AddWithValue("@Name", dept.DepartmentName);
            cmd.Parameters.AddWithValue("@Cat", (object?)dept.Category ?? DBNull.Value);

            bool success = await cmd.ExecuteNonQueryAsync() > 0;
            if (success)
            {
                await _hubContext.Clients.All.SendAsync("AdminDataRefreshed");
            }
            return success;
        }

        public async Task<bool> DeleteDepartmentAsync(string departmentId)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            // Prevents deleting built-in or global departments if needed, 
            // but for now we follow admin instructions.
            string query = "DELETE FROM departments WHERE DepartmentId = @Id";
            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Id", departmentId);

            bool success = await cmd.ExecuteNonQueryAsync() > 0;
            if (success)
            {
                await _hubContext.Clients.All.SendAsync("AdminDataRefreshed");
            }
            return success;
        }

        public async Task<bool> CancelJobAsync(int jobId, string username)
        {
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync();

            string query = @"UPDATE jobs SET 
                            Status = 'Cancelled', 
                            CancelledBy = @CancelledBy, 
                            CancelledAt = @CancelledAt 
                            WHERE Id = @Id";

            using var cmd = new MySqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@CancelledBy", username);
            cmd.Parameters.AddWithValue("@CancelledAt", DateTime.Now);
            cmd.Parameters.AddWithValue("@Id", jobId);

            bool success = await cmd.ExecuteNonQueryAsync() > 0;
            if (success)
            {
                await _hubContext.Clients.All.SendAsync("JobsRefreshed");
                await _hubContext.Clients.All.SendAsync("AdminDataRefreshed");
            }
            return success;
        }
    }
}
