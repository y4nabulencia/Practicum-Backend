using System;

namespace LicenseApi.Models
{
    public class StaffMember
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public string Role { get; set; } = null!; // e.g., "Doctor", "Nurse", "Technician"
        public string DepartmentId { get; set; } = null!;
        public string? Contact { get; set; }
        public string? Status { get; set; } // e.g., "Active", "On Leave"
    }

    public class RosterEntry
    {
        public int Id { get; set; }
        public int StaffId { get; set; }
        public string StaffName { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public DateTime ShiftDate { get; set; }
        public string ShiftType { get; set; } = null!; // "Morning", "Afternoon", "Night"
        public string? Notes { get; set; }
    }
}
