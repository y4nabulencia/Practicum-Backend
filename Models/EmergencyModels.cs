using System;

namespace LicenseApi.Models
{
    public class EmergencyCode
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!; // e.g., Blue, Red, Black
        public string ColorHex { get; set; } = "#ffffff";
        public string Description { get; set; } = null!;
        public string AudioAlertUrl { get; set; } = "default_siren.mp3";
    }

    public class ActiveAlert
    {
        public int Id { get; set; }
        public int CodeId { get; set; }
        public string Location { get; set; } = null!;
        public DateTime TriggeredAt { get; set; }
        public string TriggeredBy { get; set; } = null!;
        public bool IsDrill { get; set; }
        public bool IsActive { get; set; } = true;
        
        // Navigation-like property for UI
        public EmergencyCode? Code { get; set; }
    }
}
