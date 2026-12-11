using System.Security.Claims;
using FoodRescuePlatform.Data;
using FoodRescuePlatform.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace FoodRescuePlatform.Controllers;

[Authorize]
public class BoxReservationsController : Controller
{
    private readonly ApplicationDbContext _context;

    public BoxReservationsController(ApplicationDbContext context)
    {
        _context = context;
    }

    // Show reservation form for consumers
    [Authorize(Roles = "Consumer")]
    public async Task<IActionResult> Create(int? surplusBoxId)
    {
        await PopulateCreateDropdownsAsync(surplusBoxId);

        var model = new BoxReservation
        {
            Quantity = 1,
            SurplusBoxId = surplusBoxId ?? 0
        };

        return View(model);
    }

    // Create a new reservation and decrease box stock
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Consumer")]
    public async Task<IActionResult> Create(BoxReservation reservation)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Challenge();
        }

        // Remove fields that are set automatically in the controller
        ModelState.Remove(nameof(BoxReservation.ReservationCode));
        ModelState.Remove(nameof(BoxReservation.UserId));
        ModelState.Remove(nameof(BoxReservation.Status));
        ModelState.Remove(nameof(BoxReservation.CreatedAt));
        ModelState.Remove(nameof(BoxReservation.TotalPrice));

        var box = await _context.SurplusBoxes
            .Include(b => b.PartnerBusiness)
            .FirstOrDefaultAsync(b => b.Id == reservation.SurplusBoxId);

        var slot = await _context.PickupSlots
            .FirstOrDefaultAsync(s => s.Id == reservation.PickupSlotId && s.SurplusBoxId == reservation.SurplusBoxId);

        // Check if box exists and is active
        if (box == null || !box.IsActive)
        {
            ModelState.AddModelError(nameof(BoxReservation.SurplusBoxId), "Selected surplus box was not found or is inactive.");
        }

        // Check if pickup slot is valid and has not expired yet
        if (slot == null)
        {
            ModelState.AddModelError(nameof(BoxReservation.PickupSlotId), "Selected pickup time slot is invalid.");
        }
        else if ((slot.PickupDate.Date + slot.EndTime) <= DateTime.Now)
        {
            ModelState.AddModelError(nameof(BoxReservation.PickupSlotId), "Selected pickup time slot has already passed.");
        }

        // Check if there is enough stock
        if (box != null && reservation.Quantity > box.StockQuantity)
        {
            ModelState.AddModelError(nameof(BoxReservation.Quantity), $"Not enough stock available. Remaining stock: {box.StockQuantity}");
        }

        if (!ModelState.IsValid || box == null || slot == null)
        {
            await PopulateCreateDropdownsAsync(reservation.SurplusBoxId, reservation.PickupSlotId);
            return View(reservation);
        }

        // Use a transaction so stock update and reservation save happen together
        await using var transaction = await _context.Database.BeginTransactionAsync();

        var affectedRows = await _context.SurplusBoxes
            .Where(b => b.Id == box.Id && b.IsActive && b.StockQuantity >= reservation.Quantity)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(b => b.StockQuantity, b => b.StockQuantity - reservation.Quantity));

        if (affectedRows == 0)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(nameof(BoxReservation.Quantity), "Box stock ran out or became insufficient during the request.");
            await PopulateCreateDropdownsAsync(reservation.SurplusBoxId, reservation.PickupSlotId);
            return View(reservation);
        }

        // Set reservation details and generate a unique code
        reservation.UserId = userId;
        reservation.Status = ReservationStatus.Preparing;
        reservation.CreatedAt = DateTime.Now;
        reservation.TotalPrice = box.DiscountedPrice * reservation.Quantity;
        reservation.ReservationCode = $"FR-{DateTime.Now:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}";

        _context.BoxReservations.Add(reservation);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        TempData["SuccessMessage"] = $"Reservation created successfully! Your code: {reservation.ReservationCode}";
        return RedirectToAction(nameof(Details), new { id = reservation.Id });
    }

    // List current consumer's reservations and calculate rescued box count
    [Authorize(Roles = "Consumer")]
    public async Task<IActionResult> MyReservations()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Challenge();
        }

        var reservations = await _context.BoxReservations
            .Include(r => r.SurplusBox)
                .ThenInclude(b => b!.PartnerBusiness)
            .Include(r => r.PickupSlot)
            .Include(r => r.Review)
            .Include(r => r.ComplaintReport)
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        // Count total boxes from picked up orders
        ViewBag.TotalRescuedBoxes = reservations
            .Where(r => r.Status == ReservationStatus.PickedUp)
            .Sum(r => r.Quantity);

        return View(reservations);
    }

    // List incoming orders for the logged-in business owner
    [Authorize(Roles = "BusinessOwner")]
    public async Task<IActionResult> IncomingOrders()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Challenge();
        }

        var orders = await _context.BoxReservations
            .Include(r => r.User)
            .Include(r => r.SurplusBox)
                .ThenInclude(b => b!.PartnerBusiness)
            .Include(r => r.PickupSlot)
            .Where(r => r.SurplusBox != null &&
                        r.SurplusBox.PartnerBusiness != null &&
                        r.SurplusBox.PartnerBusiness.OwnerId == userId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        return View(orders);
    }

    // Show reservation summary and pickup code
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Challenge();
        }

        var reservation = await _context.BoxReservations
            .Include(r => r.User)
            .Include(r => r.SurplusBox)
                .ThenInclude(b => b!.PartnerBusiness)
            .Include(r => r.PickupSlot)
            .Include(r => r.Review)
            .Include(r => r.ComplaintReport)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (reservation == null)
        {
            return NotFound();
        }

        // Only the customer, the business owner, or an admin can view this page
        var isOwner = reservation.UserId == userId;
        var isBusinessOwner = reservation.SurplusBox?.PartnerBusiness?.OwnerId == userId;
        var isAdmin = User.IsInRole("Admin");

        if (!isOwner && !isBusinessOwner && !isAdmin)
        {
            return Forbid();
        }

        return View(reservation);
    }

    // Mark an order as picked up by the business owner
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "BusinessOwner")]
    public async Task<IActionResult> MarkAsPickedUp(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Challenge();
        }

        var reservation = await _context.BoxReservations
            .Include(r => r.SurplusBox)
                .ThenInclude(b => b!.PartnerBusiness)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (reservation == null)
        {
            return NotFound();
        }

        if (reservation.SurplusBox?.PartnerBusiness?.OwnerId != userId)
        {
            return Forbid();
        }

        if (reservation.Status == ReservationStatus.Cancelled)
        {
            TempData["ErrorMessage"] = "A cancelled order cannot be marked as picked up.";
            return RedirectToAction(nameof(IncomingOrders));
        }

        reservation.Status = ReservationStatus.PickedUp;
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Order {reservation.ReservationCode} has been marked as picked up.";
        return RedirectToAction(nameof(IncomingOrders));
    }

    // Cancel a preparing reservation and restore stock
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Consumer")]
    public async Task<IActionResult> Cancel(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Challenge();
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var reservation = await _context.BoxReservations
            .Include(r => r.SurplusBox)
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId);

        if (reservation == null)
        {
            return NotFound();
        }

        if (reservation.Status != ReservationStatus.Preparing)
        {
            TempData["ErrorMessage"] = "Only reservations in Preparing status can be cancelled.";
            return RedirectToAction(nameof(MyReservations));
        }

        reservation.Status = ReservationStatus.Cancelled;

        // Add cancelled quantity back to box stock
        if (reservation.SurplusBox != null)
        {
            reservation.SurplusBox.StockQuantity += reservation.Quantity;
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        TempData["SuccessMessage"] = $"Reservation {reservation.ReservationCode} has been cancelled and stock was restored.";
        return RedirectToAction(nameof(MyReservations));
    }

    // Load active boxes and valid pickup slots for dropdowns
    private async Task PopulateCreateDropdownsAsync(int? selectedBoxId = null, int? selectedSlotId = null)
    {
        var now = DateTime.Now;

        // Fetch active boxes with slots first, then filter by DateTime + TimeSpan in memory (SQLite compatibility)
        var rawBoxes = await _context.SurplusBoxes
            .Include(b => b.PartnerBusiness)
            .Include(b => b.PickupSlots)
            .Where(b => b.IsActive && b.StockQuantity > 0)
            .OrderBy(b => b.Title)
            .ToListAsync();

        var activeBoxes = rawBoxes
            .Where(b => b.PickupSlots.Any(s => (s.PickupDate.Date + s.EndTime) > now))
            .Select(b => new
            {
                b.Id,
                DisplayText = $"{b.Title} - {b.PartnerBusiness!.Name} (${b.DiscountedPrice:0.00} | Stock: {b.StockQuantity})"
            })
            .ToList();

        var rawSlots = await _context.PickupSlots
            .Include(s => s.SurplusBox)
            .Where(s => s.SurplusBox != null &&
                        s.SurplusBox.IsActive &&
                        s.SurplusBox.StockQuantity > 0)
            .ToListAsync();

        var validSlots = rawSlots
            .Where(s => (s.PickupDate.Date + s.EndTime) > now &&
                        (!selectedBoxId.HasValue || s.SurplusBoxId == selectedBoxId.Value))
            .OrderBy(s => s.PickupDate)
            .ThenBy(s => s.StartTime)
            .Select(s => new
            {
                s.Id,
                DisplayText = $"{s.SurplusBox!.Title} | {s.PickupDate:dd.MM.yyyy} ({s.StartTime:hh\\:mm} - {s.EndTime:hh\\:mm})"
            })
            .ToList();

        ViewBag.SurplusBoxes = new SelectList(activeBoxes, "Id", "DisplayText", selectedBoxId);
        ViewBag.PickupSlots = new SelectList(validSlots, "Id", "DisplayText", selectedSlotId);
    }
}