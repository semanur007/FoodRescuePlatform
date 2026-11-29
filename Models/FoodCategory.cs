using System.ComponentModel.DataAnnotations;

namespace FoodRescuePlatform.Models;

public class FoodCategory
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Category name is required."), StringLength(50)]
    public string Name { get; set; } = string.Empty;

    [StringLength(200)]
    public string? Description { get; set; }

    public ICollection<SurplusBox> SurplusBoxes { get; set; } = new List<SurplusBox>();
}