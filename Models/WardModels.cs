using System;

namespace LicenseApi.Models
{
    public class Ward
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public string DepartmentId { get; set; } = null!;
        public int TotalBeds { get; set; }
        public string Type { get; set; } = "General"; // e.g., "NICU", "ICU", "General"
    }

    public class Bed
    {
        public int Id { get; set; }
        public int WardId { get; set; }
        public string BedNumber { get; set; } = null!;
        public string Status { get; set; } = "Available"; // Available, Occupied, Maintenance, Cleaning
        public string? PatientName { get; set; }
        public string? PatientId { get; set; }
        public DateTime? AdmissionDate { get; set; }
        public string? Notes { get; set; }
    }

    public class WardStatus
    {
        public Ward Ward { get; set; } = null!;
        public List<Bed> Beds { get; set; } = new();
        public int OccupiedCount { get; set; }
        public int AvailableCount { get; set; }
    }
}
