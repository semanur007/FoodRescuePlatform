using System.ComponentModel.DataAnnotations;

namespace FoodRescuePlatform.Models;

public class PartnerBusiness
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(50)]
    public string District { get; set; } = string.Empty;

    [Required, StringLength(250)]
    public string Address { get; set; } = string.Empty;

    [Phone, StringLength(20)]
    public string? Phone { get; set; }

    public bool IsApproved { get; set; } = true;

    public string OwnerId { get; set; } = string.Empty;
    public ApplicationUser? Owner { get; set; }

    public ICollection<SurplusBox> SurplusBoxes { get; set; } = new List<SurplusBox>();
    public ICollection<BusinessReview> Reviews { get; set; } = new List<BusinessReview>();
}