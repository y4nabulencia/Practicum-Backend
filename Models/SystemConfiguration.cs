namespace LicenseApi.Models
{
    public class SystemConfiguration
    {
        public string DatabaseServer { get; set; } = string.Empty;
        public string DatabaseName { get; set; } = string.Empty;
        public string DatabaseUser { get; set; } = string.Empty;
        public string DatabasePassword { get; set; } = string.Empty;
        public int DatabasePort { get; set; } = 3306;
        public string ApiHost { get; set; } = "localhost";
        public int ApiPort { get; set; } = 5000;
        public string FrontendUrl { get; set; } = string.Empty;
        public string SignalRUrl { get; set; } = string.Empty;
        public string AdminPath { get; set; } = "/admin";
        public bool SetupCompleted { get; set; } = false;
        public string? MasterActivationKey { get; set; }
    }

    public class SetupRequest
    {
        public required string DatabaseServer { get; set; }
        public required string DatabaseName { get; set; }
        public required string DatabaseUser { get; set; }
        public required string DatabasePassword { get; set; }
        public int DatabasePort { get; set; } = 3306;
        public required string ApiHost { get; set; }
        public int ApiPort { get; set; }
        public required string FrontendUrl { get; set; }
        public required string SignalRUrl { get; set; }
        public string AdminPath { get; set; } = "/admin";
        public required string MasterActivationKey { get; set; }
        public required string SuperAdminUsername { get; set; }
        public required string SuperAdminPassword { get; set; }
        public required string SuperAdminEmail { get; set; }
    }

    public class DatabaseTestRequest
    {
        public required string Server { get; set; }
        public required string Database { get; set; }
        public required string User { get; set; }
        public required string Password { get; set; }
        public int Port { get; set; } = 3306;
    }

    public class MaintenanceMode
    {
        public int Id { get; set; }
        public bool IsEnabled { get; set; }
        public string Message { get; set; } = "System is currently under maintenance. Please check back later.";
        public DateTime? ScheduledStart { get; set; }
        public DateTime? ScheduledEnd { get; set; }
        public DateTime? ActualStart { get; set; }
        public DateTime? ActualEnd { get; set; }
        public string InitiatedBy { get; set; } = string.Empty;
        public bool AllowAdminBypass { get; set; } = true;
    }

    public class MaintenanceRequest
    {
        public required string Message { get; set; }
        public DateTime? ScheduledStart { get; set; }
        public DateTime? ScheduledEnd { get; set; }
    }
}
