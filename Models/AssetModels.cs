using System;

namespace LicenseApi.Models
{
    public class MedicalAsset
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public string SerialNumber { get; set; } = null!;
        public string DepartmentId { get; set; } = null!;
        public string? Location { get; set; }
        public string Type { get; set; } = "General"; // e.g., Ventilator, Monitor, Pump
        public string Status { get; set; } = "Operational"; // Operational, Maintenance, Faulty, Retired
        public DateTime? LastMaintenanceDate { get; set; }
        public DateTime? NextMaintenanceDate { get; set; }
        public DateTime? WarrantyExpiry { get; set; }
    }

    public class InventoryItem
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public string Category { get; set; } = "General"; // Consumables, Spare Parts
        public int StockLevel { get; set; }
        public string Unit { get; set; } = "pcs";
        public int ReorderLevel { get; set; }
        public string DepartmentId { get; set; } = null!;
    }

    public class MaintenanceLog
    {
        public int Id { get; set; }
        public int AssetId { get; set; }
        public DateTime Date { get; set; }
        public string TechnicianName { get; set; } = null!;
        public string Description { get; set; } = null!;
        public string Outcome { get; set; } = "Certified"; // Certified, Needs Repair, Retired
    }
}
