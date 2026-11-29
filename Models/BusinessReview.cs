using System.ComponentModel.DataAnnotations;

namespace FoodRescuePlatform.Models;

public class BusinessReview
{
    public int Id { get; set; }

    [Range(1, 5)]
    public int Rating { get; set; }

    [Required, StringLength(500)]
    public string Comment { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public string UserId { get; set; } = string.Empty;
    public ApplicationUser? User { get; set; }

    public int PartnerBusinessId { get; set; }
    public PartnerBusiness? PartnerBusiness { get; set; }

    public int BoxReservationId { get; set; }
    public BoxReservation? BoxReservation { get; set; }
}