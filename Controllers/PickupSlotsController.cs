using FoodRescuePlatform.Data;
using FoodRescuePlatform.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FoodRescuePlatform.Controllers;

// Manages pickup time slots associated with a specific surplus box.
public class PickupSlotsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public PickupSlotsController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    // GET: PickupSlots?boxId=5
    // Lists all pickup slots for the selected surplus box in chronological order.
    public async Task<IActionResult> Index(int? boxId)
    {
        if (boxId == null) return NotFound();

        var box = await _context.SurplusBoxes
            .Include(b => b.PartnerBusiness)
            .Include(b => b.PickupSlots)
            .FirstOrDefaultAsync(b => b.Id == boxId);

        if (box == null) return NotFound();

        ViewBag.Box = box;

        // Sort in memory to avoid SQLite TimeSpan ORDER BY limitation
        var sortedSlots = box.PickupSlots
            .OrderBy(s => s.PickupDate)
            .ThenBy(s => s.StartTime)
            .ToList();

        return View(sortedSlots);
    }

    // GET: PickupSlots/Create?boxId=5
    // Displays the form to add a new pickup time slot for a box.
    [Authorize(Roles = "BusinessOwner,Admin")]
    public async Task<IActionResult> Create(int? boxId)
    {
        if (boxId == null) return NotFound();

        var box = await _context.SurplusBoxes
            .Include(b => b.PartnerBusiness)
            .FirstOrDefaultAsync(b => b.Id == boxId);

        if (box == null) return NotFound();

        // Verify that the current user owns the business (unless Admin)
        var userId = _userManager.GetUserId(User);
        if (!User.IsInRole("Admin") && box.PartnerBusiness?.OwnerId != userId)
        {
            return Forbid();
        }

        ViewBag.BoxTitle = box.Title;
        var model = new PickupSlot
        {
            SurplusBoxId = box.Id,
            PickupDate = DateTime.Today
        };

        return View(model);
    }

    // POST: PickupSlots/Create
    // Validates chronological time order and saves the new pickup slot.
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "BusinessOwner,Admin")]
    public async Task<IActionResult> Create(PickupSlot slot)
    {
        var box = await _context.SurplusBoxes
            .Include(b => b.PartnerBusiness)
            .FirstOrDefaultAsync(b => b.Id == slot.SurplusBoxId);

        if (box == null) return NotFound();

        var userId = _userManager.GetUserId(User);
        if (!User.IsInRole("Admin") && box.PartnerBusiness?.OwnerId != userId)
        {
            return Forbid();
        }

        // Business Rule: End time must be strictly later than start time
        if (slot.EndTime <= slot.StartTime)
        {
            ModelState.AddModelError("EndTime", "End time must be later than start time.");
        }

        if (ModelState.IsValid)
        {
            _context.PickupSlots.Add(slot);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Pickup slot added successfully.";
            return RedirectToAction(nameof(Index), new { boxId = slot.SurplusBoxId });
        }

        ViewBag.BoxTitle = box.Title;
        return View(slot);
    }

    // GET: PickupSlots/Delete/5
    // Displays a confirmation page before deleting a pickup slot.
    [Authorize(Roles = "BusinessOwner,Admin")]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();

        var slot = await _context.PickupSlots
            .Include(s => s.SurplusBox)
                .ThenInclude(b => b!.PartnerBusiness)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (slot == null) return NotFound();

        var userId = _userManager.GetUserId(User);
        if (!User.IsInRole("Admin") && slot.SurplusBox?.PartnerBusiness?.OwnerId != userId)
        {
            return Forbid();
        }

        return View(slot);
    }

    // POST: PickupSlots/Delete/5
    // Deletes the pickup slot only if it has no existing customer reservations.
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "BusinessOwner,Admin")]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var slot = await _context.PickupSlots
            .Include(s => s.SurplusBox)
                .ThenInclude(b => b!.PartnerBusiness)
            .Include(s => s.Reservations)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (slot == null) return NotFound();

        var userId = _userManager.GetUserId(User);
        if (!User.IsInRole("Admin") && slot.SurplusBox?.PartnerBusiness?.OwnerId != userId)
        {
            return Forbid();
        }

        int boxId = slot.SurplusBoxId;

        // Data integrity check: prevent deleting a slot that already has reservations
        if (slot.Reservations.Any())
        {
            TempData["Error"] = "This pickup slot cannot be deleted because it has existing reservations.";
            return RedirectToAction(nameof(Index), new { boxId });
        }

        _context.PickupSlots.Remove(slot);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Pickup slot deleted successfully.";
        return RedirectToAction(nameof(Index), new { boxId });
    }
}