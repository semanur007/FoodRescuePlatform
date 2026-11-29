using System.ComponentModel.DataAnnotations;

namespace FoodRescuePlatform.Models;

public class ComplaintReport
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    public string Reason { get; set; } = string.Empty;

    [Required, StringLength(500)]
    public string Description { get; set; } = string.Empty;

    public bool IsResolved { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public int BoxReservationId { get; set; }
    public BoxReservation? BoxReservation { get; set; }
}