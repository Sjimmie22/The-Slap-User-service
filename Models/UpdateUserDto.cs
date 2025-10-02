using System.ComponentModel.DataAnnotations;

namespace userService.Models
{
    public class UpdateUserDto
    {
        [Required]
        [MaxLength(50)]
        public string? Name { get; set; }
    }
}

