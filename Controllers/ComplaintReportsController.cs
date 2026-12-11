using System.Security.Claims;
using FoodRescuePlatform.Data;
using FoodRescuePlatform.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FoodRescuePlatform.Controllers;

[Authorize]
public class ComplaintReportsController : Controller
{
    private readonly ApplicationDbContext _context;

    public ComplaintReportsController(ApplicationDbContext context)
    {
        _context = context;
    }

    // Admin lists all complaint reports; Consumer lists their own reports
    public async Task<IActionResult> Index()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Challenge();

        var query = _context.ComplaintReports
            .Include(c => c.BoxReservation)
                .ThenInclude(r => r!.SurplusBox)
                    .ThenInclude(b => b!.PartnerBusiness)
            .Include(c => c.BoxReservation)
                .ThenInclude(r => r!.User)
            .AsQueryable();

        if (!User.IsInRole("Admin"))
        {
            query = query.Where(c => c.BoxReservation != null && c.BoxReservation.UserId == userId);
        }

        var reports = await query.OrderByDescending(c => c.CreatedAt).ToListAsync();
        return View(reports);
    }

    // Consumer opens complaint form for a specific reservation
    [Authorize(Roles = "Consumer")]
    public async Task<IActionResult> Create(int? reservationId)
    {
        if (reservationId == null) return NotFound();

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var reservation = await _context.BoxReservations
            .Include(r => r.SurplusBox)
            .Include(r => r.ComplaintReport)
            .FirstOrDefaultAsync(r => r.Id == reservationId && r.UserId == userId);

        if (reservation == null) return NotFound();

        if (reservation.ComplaintReport != null)
        {
            TempData["ErrorMessage"] = "A complaint has already been submitted for this reservation.";
            return RedirectToAction("MyReservations", "BoxReservations");
        }

        ViewBag.ReservationCode = reservation.ReservationCode;
        ViewBag.BoxTitle = reservation.SurplusBox?.Title;

        var model = new ComplaintReport { BoxReservationId = reservation.Id };
        return View(model);
    }

    // Consumer submits complaint report
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Consumer")]
    public async Task<IActionResult> Create(ComplaintReport report)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Challenge();

        ModelState.Remove(nameof(ComplaintReport.IsResolved));
        ModelState.Remove(nameof(ComplaintReport.CreatedAt));
        ModelState.Remove(nameof(ComplaintReport.BoxReservation));

        var reservation = await _context.BoxReservations
            .Include(r => r.SurplusBox)
            .Include(r => r.ComplaintReport)
            .FirstOrDefaultAsync(r => r.Id == report.BoxReservationId && r.UserId == userId);

        if (reservation == null) return NotFound();

        if (reservation.ComplaintReport != null)
        {
            ModelState.AddModelError("", "A complaint already exists for this reservation.");
        }

        if (ModelState.IsValid)
        {
            report.IsResolved = false;
            report.CreatedAt = DateTime.Now;

            _context.ComplaintReports.Add(report);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Complaint report submitted successfully.";
            return RedirectToAction(nameof(Index));
        }

        ViewBag.ReservationCode = reservation.ReservationCode;
        ViewBag.BoxTitle = reservation.SurplusBox?.Title;
        return View(report);
    }

    // Admin marks a complaint as resolved
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Resolve(int id)
    {
        var report = await _context.ComplaintReports.FindAsync(id);
        if (report == null) return NotFound();

        report.IsResolved = true;
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Complaint marked as resolved.";
        return RedirectToAction(nameof(Index));
    }

    // Admin deletes a complaint record
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id)
    {
        var report = await _context.ComplaintReports.FindAsync(id);
        if (report != null)
        {
            _context.ComplaintReports.Remove(report);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Complaint report deleted.";
        }

        return RedirectToAction(nameof(Index));
    }
}