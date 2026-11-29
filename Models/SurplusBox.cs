using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FoodRescuePlatform.Models;

public class SurplusBox
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    public string Title { get; set; } = string.Empty;

    [StringLength(300)]
    public string? Description { get; set; }

    [Range(1, 10000), Column(TypeName = "decimal(18,2)")]
    public decimal OriginalPrice { get; set; }

    [Range(1, 10000), Column(TypeName = "decimal(18,2)")]
    public decimal DiscountedPrice { get; set; }

    [Range(0, 500)]
    public int StockQuantity { get; set; }

    public bool IsActive { get; set; } = true;

    public int PartnerBusinessId { get; set; }
    public PartnerBusiness? PartnerBusiness { get; set; }

    public int FoodCategoryId { get; set; }
    public FoodCategory? FoodCategory { get; set; }

    public ICollection<PickupSlot> PickupSlots { get; set; } = new List<PickupSlot>();
    public ICollection<BoxReservation> Reservations { get; set; } = new List<BoxReservation>();
}