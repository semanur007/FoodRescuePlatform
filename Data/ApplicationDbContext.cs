using FoodRescuePlatform.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace FoodRescuePlatform.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options) { }

    public DbSet<FoodCategory> FoodCategories => Set<FoodCategory>();
    public DbSet<PartnerBusiness> PartnerBusinesses => Set<PartnerBusiness>();
    public DbSet<SurplusBox> SurplusBoxes => Set<SurplusBox>();
    public DbSet<PickupSlot> PickupSlots => Set<PickupSlot>();
    public DbSet<BoxReservation> BoxReservations => Set<BoxReservation>();
    public DbSet<BusinessReview> BusinessReviews => Set<BusinessReview>();
    public DbSet<ComplaintReport> ComplaintReports => Set<ComplaintReport>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<BoxReservation>()
            .HasOne(r => r.SurplusBox)
            .WithMany(b => b.Reservations)
            .HasForeignKey(r => r.SurplusBoxId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<BoxReservation>()
            .HasOne(r => r.PickupSlot)
            .WithMany(s => s.Reservations)
            .HasForeignKey(r => r.PickupSlotId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<BusinessReview>()
            .HasOne(r => r.PartnerBusiness)
            .WithMany(b => b.Reviews)
            .HasForeignKey(r => r.PartnerBusinessId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}