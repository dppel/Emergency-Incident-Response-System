using System.ComponentModel.DataAnnotations;

namespace Kartes.Models
{
    public class UserIdentityMapping
    {
        [Key]
        [Required]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string PersistentId { get; set; } = string.Empty;

        [Required]
        public string FullName { get; set; } = string.Empty;
    }
}
