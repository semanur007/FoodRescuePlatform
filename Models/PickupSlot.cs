using System.ComponentModel.DataAnnotations;

namespace FoodRescuePlatform.Models;

public class PickupSlot
{
    public int Id { get; set; }

    [DataType(DataType.Date)]
    public DateTime PickupDate { get; set; }

    [DataType(DataType.Time)]
    public TimeSpan StartTime { get; set; }

    [DataType(DataType.Time)]
    public TimeSpan EndTime { get; set; }

    public int SurplusBoxId { get; set; }
    public SurplusBox? SurplusBox { get; set; }

    public ICollection<BoxReservation> Reservations { get; set; } = new List<BoxReservation>();
}