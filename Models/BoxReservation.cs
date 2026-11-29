using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FoodRescuePlatform.Models;

public enum ReservationStatus
{
    Preparing,
    PickedUp,
    Cancelled
}

public class BoxReservation
{
    public int Id { get; set; }

    [Required, StringLength(20)]
    public string ReservationCode { get; set; } = string.Empty;

    [Range(1, 10)]
    public int Quantity { get; set; } = 1;

    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalPrice { get; set; }

    public ReservationStatus Status { get; set; } = ReservationStatus.Preparing;
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public string UserId { get; set; } = string.Empty;
    public ApplicationUser? User { get; set; }

    public int SurplusBoxId { get; set; }
    public SurplusBox? SurplusBox { get; set; }

    public int PickupSlotId { get; set; }
    public PickupSlot? PickupSlot { get; set; }

    public BusinessReview? Review { get; set; }
    public ComplaintReport? ComplaintReport { get; set; }
}