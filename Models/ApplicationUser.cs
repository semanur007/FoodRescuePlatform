using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;

namespace FoodRescuePlatform.Models;

public class ApplicationUser : IdentityUser
{
    [Required, StringLength(100)]
    public string FullName { get; set; } = string.Empty;

    public ICollection<PartnerBusiness> OwnedBusinesses { get; set; } = new List<PartnerBusiness>();
    public ICollection<BoxReservation> Reservations { get; set; } = new List<BoxReservation>();
    public ICollection<BusinessReview> Reviews { get; set; } = new List<BusinessReview>();
}