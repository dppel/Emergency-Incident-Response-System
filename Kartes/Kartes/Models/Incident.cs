using System;
using System.ComponentModel.DataAnnotations;

namespace Kartes.Models
{
    public class Incident
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public DateTime Date { get; set; } = DateTime.Now;

        [Required]
        public string Street { get; set; } = string.Empty;

        public string? Number { get; set; }

        // Προσθήκη Latitude/Longitude για να διορθωθούν τα σφάλματα στα Views
        public double Latitude { get; set; }
        public double Longitude { get; set; }

        [Required]
        public string EventType { get; set; } = string.Empty;

        public string? PoliceDepartment { get; set; }
        public string? Description { get; set; }
        public string Priority { get; set; } = "Χαμηλή";
        public string Status { get; set; } = "Ενεργό";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}