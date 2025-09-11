using System.ComponentModel.DataAnnotations;

namespace LicenseApi.Models
{
    public class LicenseRequest
    {
        public string Username { get; set; } = null!;
        public string Department { get; set; } = null!;
        public DateTime? ExpiryDate { get; set; }
    }

    public class LicenseValidationRequest
    {
        public string LicenseKey { get; set; } = null!;
        public string HWID { get; set; } = null!;
        public string Department { get; set; } = null!;
        public string DepartmentId { get; set; } = null!;
    }

    public class LicenseValidationResult
    {
        public bool IsValid { get; set; }
        public string Reason { get; set; } = null!;
        public string AssignedTo { get; set; } = null!;
        public string HWID { get; set; } = null!;
        public DateTime ExpiryDate { get; set; }
        public bool IsActive { get; set; }
        public string Department { get; set; } = null!;
        public string DepartmentId { get; set; } = null!;
    }

    public class LicenseStatusUpdate
    {
        public string LicenseKey { get; set; } = null!;
        public bool IsActive { get; set; }
    }

    public class LoginRequest
    {
        public required string Username { get; set; }
        public required string Password { get; set; }
        public required string DepartmentId { get; set; }
    }

    public class LoginResponse
    {
        public bool Success { get; set; }
        public required string Message { get; set; }
        public string? DepartmentId { get; set; }
    }

    public class License
    {
        public required string LicenseKey { get; set; }
        public required string Username { get; set; }
        public required string Department { get; set; }
        public DateTime IssueDate { get; set; }
        public DateTime ExpiryDate { get; set; }
        public bool IsActive { get; set; }
        public required string HWID { get; set; }
        public required string DepartmentId { get; set; }
    }

    public class User
    {
        public string Username { get; set; } = null!;
        public string DepartmentId { get; set; } = null!;
    }
}