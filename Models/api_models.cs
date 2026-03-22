using System.ComponentModel.DataAnnotations;

namespace LicenseApi.Models
{
    public class VoucherUpdateRequest
    {
        public string Username { get; set; } = null!;
        public string Department { get; set; } = null!;
        public string LicenseType { get; set; } = "Individual"; // Individual or Department
        public DateTime? ExpiryDate { get; set; }
        public string? AdminUsername { get; set; }
        public string? AdminSecretKey { get; set; }
    }

    public class LicenseValidationRequest
    {
        public string LicenseKey { get; set; } = null!;
        public string HWID { get; set; } = null!;
        public string Department { get; set; } = null!;
        public string DepartmentId { get; set; } = null!;
        public string? AdminUsername { get; set; }
        public string? AdminSecretKey { get; set; }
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
        public string LicenseType { get; set; } = null!;
    }

    public class LicenseStatusUpdate
    {
        public string LicenseKey { get; set; } = null!;
        public bool IsActive { get; set; }
        public string? AdminUsername { get; set; }
    }

    public class LoginRequest
    {
        public required string Username { get; set; }
        public required string Password { get; set; }
        public string HWID { get; set; } = string.Empty;
        public string MachineDepartmentId { get; set; } = string.Empty;
    }

    public class AdminLoginRequest
    {
        public required string SecretKey { get; set; }
    }

    public class RegisterRequest
    {
        public required string Username { get; set; }
        public required string Password { get; set; }
        public required string LicenseKey { get; set; }
        public string? HWID { get; set; }
    }

    public class LoginResponse
    {
        public bool Success { get; set; }
        public required string Message { get; set; }
        public string? DepartmentId { get; set; }
        public string? DepartmentName { get; set; }
        public string? Role { get; set; }
        public string? DepartmentCategory { get; set; }
        public string AccountType { get; set; } = "Individual";
        public bool IsRevoked { get; set; } = false;
        public bool IsSecurityViolation { get; set; } = false;
        
        // Detailed user info for revocation modal
        public string? Username { get; set; }
        public string? LicenseKey { get; set; }
        public string? UserRole { get; set; }
        public string? AppealStatus { get; set; }
        public string? AdminNotes { get; set; }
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
        public string LicenseType { get; set; } = "Individual";
    }

    public class User
    {
        public string Username { get; set; } = null!;
        public string DepartmentId { get; set; } = null!;
        public string DepartmentName { get; set; } = null!;
        public string Role { get; set; } = null!;
        public string? DepartmentCategory { get; set; }
        public string AccountType { get; set; } = "Individual";
        public string LastHwid { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        public DateTime? ExpiryDate { get; set; }
        public string LicenseKey { get; set; } = string.Empty;
    }

    public class JobEntry
    {
        public int JobId { get; set; }
        public string Title { get; set; } = null!;
        public string Description { get; set; } = null!;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public DateTime IssueDate { get; set; }
        public string BackColorHex { get; set; } = null!;
        public string Status { get; set; } = null!;
        public string DepartmentId { get; set; } = null!;
        public string DepartmentName { get; set; } = string.Empty;

        // --- HMS Extensions ---
        public string? Location { get; set; } // e.g., "NICU Ward A, Bed 4"
        public string? Priority { get; set; } // e.g., "Emergency", "Routine"
        public string? RequestedByDeptId { get; set; } // The department that needs the work
        public string? RequestedByUsername { get; set; }
        public string? AssignedToUsername { get; set; } // The specific technician/nurse assigned

        // --- Cancellation ---
        public string? CancelledBy { get; set; }
        public DateTime? CancelledAt { get; set; }
    }

    public class Department
    {
        public string DepartmentId { get; set; } = null!;
        public string DepartmentName { get; set; } = null!;
        public string? Category { get; set; }
    }

    public class UserUpdateRequested
    {
        public string AccountType { get; set; } = null!;
        public string DepartmentId { get; set; } = null!;
        public string Role { get; set; } = null!;
        public string? AdminUsername { get; set; }
        public string? AdminSecretKey { get; set; }
        public DateTime? ExpiryDate { get; set; }
    }

    public class LicenseAppeal
    {
        public int Id { get; set; }
        public required string Username { get; set; }
        public required string LicenseKey { get; set; }
        public required string Reason { get; set; }
        public string Status { get; set; } = "Pending";
        public string? AccountType { get; set; }
        public string? AdminNotes { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class AppealRequest
    {
        public required string Username { get; set; }
        public required string LicenseKey { get; set; }
        public required string Reason { get; set; }
        public string? AccountType { get; set; }
    }

    public class AppealResolutionRequest
    {
        public int AppealId { get; set; }
        public required string Status { get; set; }
        public string? AdminNotes { get; set; }
    }

    public class UserSettings
    {
        public string Username { get; set; } = null!;
        public bool DarkMode { get; set; }
        public string AccentColor { get; set; } = "#1e40af";
        public string SelectedFont { get; set; } = "Outfit";
        public bool SidebarCollapsed { get; set; }
        public bool NotificationUpcoming { get; set; } = true;
        public bool NotificationHalfway { get; set; } = true;
        public bool NotificationEnding { get; set; } = true;
        public bool NotificationFinished { get; set; } = true;
        public bool ShowProjectCalendar { get; set; } = true;
    }

    public class NotificationHistoryItem
    {
        public int Id { get; set; }
        public string Username { get; set; } = null!;
        public string Title { get; set; } = null!;
        public string Message { get; set; } = null!;
        public string Type { get; set; } = "info";
        public bool IsRead { get; set; }
        public DateTime Timestamp { get; set; }
    }

    // Machine Registration Models
    public class MachineRegistration
    {
        public int Id { get; set; }
        public required string HWID { get; set; }
        public required string DepartmentId { get; set; }
        public required string DepartmentName { get; set; }
        public DateTime RegisteredAt { get; set; }
        public DateTime LastUsedAt { get; set; }
        public string? RegisteredBy { get; set; }
        public int ResetCount { get; set; } = 0;
        public DateTime? LastResetAt { get; set; }
        public string? LastResetBy { get; set; }
        public bool IsActive { get; set; } = true;
        public string? Notes { get; set; }
    }

    public class MachineResetRequest
    {
        public required string HWID { get; set; }
        public string? AdminUsername { get; set; }
        public required string Reason { get; set; }
    }

    public class MachineResetResponse
    {
        public bool Success { get; set; }
        public required string Message { get; set; }
        public int? CooldownHoursRemaining { get; set; }
    }

    public class MachineInfo
    {
        public required string HWID { get; set; }
        public required string DepartmentName { get; set; }
        public string? RegisteredBy { get; set; }
        public DateTime LastUsedAt { get; set; }
        public int ResetCount { get; set; }
        public bool CanReset { get; set; }
        public string? CooldownMessage { get; set; }
    }

    public class AuditLog
    {
        public int Id { get; set; }
        public required string Action { get; set; }
        public required string PerformedBy { get; set; }
        public string? Target { get; set; }
        public string? Details { get; set; }
        public DateTime Timestamp { get; set; }
    }

    // Workstation Access Control Models
    public class WorkstationRegistrationRequest
    {
        public required string HWID { get; set; }
        public required string Username { get; set; }
        public required string CurrentDepartmentName { get; set; }
        public required string DepartmentName { get; set; }
        public required string Reason { get; set; }
    }

    public class WorkstationRequest
    {
        public int Id { get; set; }
        public required string HWID { get; set; }
        public required string Username { get; set; }
        public required string CurrentDepartmentName { get; set; }
        public required string DepartmentName { get; set; }
        public required string Reason { get; set; }
        public string Status { get; set; } = "Pending";
        public DateTime CreatedAt { get; set; }
        public string? AdminNotes { get; set; }
        public string? ResolvedBy { get; set; }
    }

    public class WorkstationRequestResolution
    {
        public int RequestId { get; set; }
        public required string Status { get; set; }
        public string? AdminNotes { get; set; }
        public string? AdminUsername { get; set; }
    }

    public class MasterKeyRequest
    {
        public string Key { get; set; } = null!;
    }

    public class AdminRegisterRequest
    {
        public required string Username { get; set; }
        public required string Password { get; set; }
        public required string DepartmentId { get; set; }
        public string? AdminUsername { get; set; }
    }
}
