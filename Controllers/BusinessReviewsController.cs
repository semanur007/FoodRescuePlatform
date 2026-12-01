using System.Security.Claims;
using FoodRescuePlatform.Data;
using FoodRescuePlatform.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FoodRescuePlatform.Controllers;

public class BusinessReviewsController : Controller
{
    private readonly ApplicationDbContext _context;

    public BusinessReviewsController(ApplicationDbContext context)
    {
        _context = context;
    }

    // Show reviews for a business (or all reviews) and average rating
    public async Task<IActionResult> Index(int? businessId)
    {
        var reviewsQuery = _context.BusinessReviews
            .Include(r => r.User)
            .Include(r => r.PartnerBusiness)
            .Include(r => r.BoxReservation)
            .AsQueryable();

        if (businessId.HasValue)
        {
            reviewsQuery = reviewsQuery.Where(r => r.PartnerBusinessId == businessId.Value);

            var business = await _context.PartnerBusinesses
                .FirstOrDefaultAsync(b => b.Id == businessId.Value);

            ViewBag.BusinessName = business?.Name;
            ViewBag.BusinessId = businessId.Value;

            // Calculate average rating for the selected business
            var ratings = await reviewsQuery.Select(r => r.Rating).ToListAsync();
            ViewBag.AverageRating = ratings.Count > 0 ? Math.Round(ratings.Average(), 1) : 0.0;
            ViewBag.ReviewCount = ratings.Count;
        }
        else
        {
            var allRatings = await reviewsQuery.Select(r => r.Rating).ToListAsync();
            ViewBag.AverageRating = allRatings.Count > 0 ? Math.Round(allRatings.Average(), 1) : 0.0;
            ViewBag.ReviewCount = allRatings.Count;
        }

        // Load complaints so users and admins can see reported issues
        var complaints = await _context.ComplaintReports
            .Include(c => c.BoxReservation)
                .ThenInclude(res => res!.SurplusBox)
                    .ThenInclude(box => box!.PartnerBusiness)
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync();

        if (businessId.HasValue)
        {
            complaints = complaints
                .Where(c => c.BoxReservation?.SurplusBox?.PartnerBusinessId == businessId.Value)
                .ToList();
        }

        ViewBag.Complaints = complaints;

        var reviews = await reviewsQuery
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        return View(reviews);
    }

    // Show review and optional complaint form for a picked-up reservation
    [Authorize(Roles = "Consumer")]
    public async Task<IActionResult> Create(int reservationId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Challenge();
        }

        var reservation = await _context.BoxReservations
            .Include(r => r.SurplusBox)
                .ThenInclude(b => b!.PartnerBusiness)
            .Include(r => r.Review)
            .Include(r => r.ComplaintReport)
            .FirstOrDefaultAsync(r => r.Id == reservationId && r.UserId == userId);

        if (reservation == null)
        {
            return NotFound();
        }

        // Allow review only if the order is picked up
        if (reservation.Status != ReservationStatus.PickedUp)
        {
            TempData["ErrorMessage"] = "You can only review orders that have been picked up.";
            return RedirectToAction("MyReservations", "BoxReservations");
        }

        ViewBag.Reservation = reservation;
        ViewBag.BusinessName = reservation.SurplusBox?.PartnerBusiness?.Name;

        var model = new BusinessReview
        {
            BoxReservationId = reservation.Id,
            PartnerBusinessId = reservation.SurplusBox?.PartnerBusinessId ?? 0,
            Rating = 5
        };

        return View(model);
    }

    // Save review and optional complaint report
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Consumer")]
    public async Task<IActionResult> Create(
        BusinessReview review,
        string? complaintReason,
        string? complaintDescription)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Challenge();
        }

        ModelState.Remove(nameof(BusinessReview.UserId));
        ModelState.Remove(nameof(BusinessReview.CreatedAt));
        ModelState.Remove(nameof(BusinessReview.PartnerBusinessId));

        var reservation = await _context.BoxReservations
            .Include(r => r.SurplusBox)
                .ThenInclude(b => b!.PartnerBusiness)
            .Include(r => r.Review)
            .Include(r => r.ComplaintReport)
            .FirstOrDefaultAsync(r => r.Id == review.BoxReservationId && r.UserId == userId);

        if (reservation == null)
        {
            return NotFound();
        }

        // Block reviews if reservation status is not PickedUp
        if (reservation.Status != ReservationStatus.PickedUp)
        {
            ModelState.AddModelError(string.Empty, "You cannot submit a review before picking up your order.");
        }

        if (reservation.Review != null)
        {
            ModelState.AddModelError(string.Empty, "A review has already been submitted for this reservation.");
        }

        bool hasComplaintInput = !string.IsNullOrWhiteSpace(complaintReason) || !string.IsNullOrWhiteSpace(complaintDescription);
        if (hasComplaintInput)
        {
            if (string.IsNullOrWhiteSpace(complaintReason))
            {
                ModelState.AddModelError(string.Empty, "Complaint reason is required when reporting an issue.");
            }
            if (string.IsNullOrWhiteSpace(complaintDescription))
            {
                ModelState.AddModelError(string.Empty, "Complaint description is required when reporting an issue.");
            }
            if (reservation.ComplaintReport != null)
            {
                ModelState.AddModelError(string.Empty, "A complaint report already exists for this reservation.");
            }
        }

        if (!ModelState.IsValid)
        {
            ViewBag.Reservation = reservation;
            ViewBag.BusinessName = reservation.SurplusBox?.PartnerBusiness?.Name;
            return View(review);
        }

        review.UserId = userId;
        review.PartnerBusinessId = reservation.SurplusBox!.PartnerBusinessId;
        review.CreatedAt = DateTime.Now;

        _context.BusinessReviews.Add(review);

        // Create a complaint report if the user filled complaint fields
        if (hasComplaintInput)
        {
            var complaint = new ComplaintReport
            {
                BoxReservationId = reservation.Id,
                Reason = complaintReason!.Trim(),
                Description = complaintDescription!.Trim(),
                IsResolved = false,
                CreatedAt = DateTime.Now
            };

            _context.ComplaintReports.Add(complaint);
        }

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Your review has been saved.";
        return RedirectToAction(nameof(Index), new { businessId = review.PartnerBusinessId });
    }

    // Show delete confirmation page for Admin
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var review = await _context.BusinessReviews
            .Include(r => r.User)
            .Include(r => r.PartnerBusiness)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (review == null)
        {
            return NotFound();
        }

        return View(review);
    }

    // Delete review after confirmation (Admin only)
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var review = await _context.BusinessReviews.FindAsync(id);
        if (review == null)
        {
            return NotFound();
        }

        var businessId = review.PartnerBusinessId;
        _context.BusinessReviews.Remove(review);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Review deleted by admin moderation.";
        return RedirectToAction(nameof(Index), new { businessId });
    }
}