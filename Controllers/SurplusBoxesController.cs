using FoodRescuePlatform.Data;
using FoodRescuePlatform.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace FoodRescuePlatform.Controllers;

// Handles listing, filtering, viewing, creating, editing, and deleting surplus food boxes.
public class SurplusBoxesController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public SurplusBoxesController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    // GET: SurplusBoxes
    // Public marketplace view: lists only active boxes with optional category and business filters.
    public async Task<IActionResult> Index(int? categoryId, int? businessId)
    {
        var query = _context.SurplusBoxes
            .Include(b => b.FoodCategory)
            .Include(b => b.PartnerBusiness)
            .Include(b => b.PickupSlots)
            .Where(b => b.IsActive);

        // Apply category filter if selected
        if (categoryId.HasValue)
        {
            query = query.Where(b => b.FoodCategoryId == categoryId.Value);
        }

        // Apply partner business filter if selected
        if (businessId.HasValue)
        {
            query = query.Where(b => b.PartnerBusinessId == businessId.Value);
        }

        // Populate filter dropdowns for the view
        ViewBag.Categories = new SelectList(
            await _context.FoodCategories.OrderBy(c => c.Name).ToListAsync(),
            "Id", "Name", categoryId);

        ViewBag.Businesses = new SelectList(
            await _context.PartnerBusinesses.OrderBy(p => p.Name).ToListAsync(),
            "Id", "Name", businessId);

        var boxes = await query.OrderByDescending(b => b.Id).ToListAsync();
        return View(boxes);
    }

    // GET: SurplusBoxes/MyBoxes
    // Management panel: shows all boxes for Admin, or only owned business boxes for BusinessOwner.
    [Authorize(Roles = "BusinessOwner,Admin")]
    public async Task<IActionResult> MyBoxes()
    {
        var userId = _userManager.GetUserId(User);

        var query = _context.SurplusBoxes
            .Include(b => b.FoodCategory)
            .Include(b => b.PartnerBusiness)
            .Include(b => b.PickupSlots)
            .AsQueryable();

        // Restrict non-admin users to their own businesses' boxes
        if (!User.IsInRole("Admin"))
        {
            query = query.Where(b => b.PartnerBusiness != null && b.PartnerBusiness.OwnerId == userId);
        }

        var myBoxes = await query.OrderByDescending(b => b.Id).ToListAsync();
        return View(myBoxes);
    }

    // GET: SurplusBoxes/Details/5
    // Displays detailed box information along with chronologically sorted pickup slots.
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();

        var box = await _context.SurplusBoxes
            .Include(b => b.FoodCategory)
            .Include(b => b.PartnerBusiness)
            .Include(b => b.PickupSlots)
            .FirstOrDefaultAsync(b => b.Id == id);

        if (box == null) return NotFound();

        // Sort pickup slots in memory because SQLite does not support ORDER BY on TimeSpan
        box.PickupSlots = box.PickupSlots
            .OrderBy(s => s.PickupDate)
            .ThenBy(s => s.StartTime)
            .ToList();

        return View(box);
    }

    // GET: SurplusBoxes/Create
    // Displays the form to create a new surplus box.
    [Authorize(Roles = "BusinessOwner,Admin")]
    public async Task<IActionResult> Create()
    {
        await PopulateDropdownsAsync();
        return View();
    }

    // POST: SurplusBoxes/Create
    // Validates business rules and saves a new surplus box to the database.
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "BusinessOwner,Admin")]
    public async Task<IActionResult> Create(SurplusBox box)
    {
        // Business Rule 1: Discounted price must be strictly lower than original price
        if (box.DiscountedPrice >= box.OriginalPrice)
        {
            ModelState.AddModelError("DiscountedPrice", "Discounted price must be lower than the original price.");
        }

        // Business Rule 2: Initial stock must be at least 1
        if (box.StockQuantity < 1)
        {
            ModelState.AddModelError("StockQuantity", "Stock quantity must be at least 1.");
        }

        // Ownership check: BusinessOwner can only create boxes for their own business
        if (!User.IsInRole("Admin"))
        {
            var userId = _userManager.GetUserId(User);
            var isOwner = await _context.PartnerBusinesses
                .AnyAsync(p => p.Id == box.PartnerBusinessId && p.OwnerId == userId);

            if (!isOwner)
            {
                ModelState.AddModelError("PartnerBusinessId", "You can only create boxes for your own business.");
            }
        }

        if (ModelState.IsValid)
        {
            _context.SurplusBoxes.Add(box);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Surplus box created successfully.";
            return RedirectToAction(nameof(MyBoxes));
        }

        await PopulateDropdownsAsync(box.FoodCategoryId, box.PartnerBusinessId);
        return View(box);
    }

    // GET: SurplusBoxes/Edit/5
    // Loads an existing surplus box for editing after verifying ownership.
    [Authorize(Roles = "BusinessOwner,Admin")]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();

        var box = await _context.SurplusBoxes
            .Include(b => b.PartnerBusiness)
            .FirstOrDefaultAsync(b => b.Id == id);

        if (box == null) return NotFound();

        // Prevent unauthorized users from editing another business's box
        var userId = _userManager.GetUserId(User);
        if (!User.IsInRole("Admin") && box.PartnerBusiness?.OwnerId != userId)
        {
            return Forbid();
        }

        await PopulateDropdownsAsync(box.FoodCategoryId, box.PartnerBusinessId);
        return View(box);
    }

    // POST: SurplusBoxes/Edit/5
    // Updates an existing surplus box after validating ownership and pricing rules.
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "BusinessOwner,Admin")]
    public async Task<IActionResult> Edit(int id, SurplusBox box)
    {
        if (id != box.Id) return NotFound();

        var existingBox = await _context.SurplusBoxes
            .Include(b => b.PartnerBusiness)
            .FirstOrDefaultAsync(b => b.Id == id);

        if (existingBox == null) return NotFound();

        var userId = _userManager.GetUserId(User);
        if (!User.IsInRole("Admin") && existingBox.PartnerBusiness?.OwnerId != userId)
        {
            return Forbid();
        }

        // Validate that discounted price remains lower than original price
        if (box.DiscountedPrice >= box.OriginalPrice)
        {
            ModelState.AddModelError("DiscountedPrice", "Discounted price must be lower than the original price.");
        }

        if (ModelState.IsValid)
        {
            // Update only editable fields to prevent over-posting
            existingBox.Title = box.Title;
            existingBox.Description = box.Description;
            existingBox.OriginalPrice = box.OriginalPrice;
            existingBox.DiscountedPrice = box.DiscountedPrice;
            existingBox.StockQuantity = box.StockQuantity;
            existingBox.IsActive = box.IsActive;
            existingBox.FoodCategoryId = box.FoodCategoryId;

            await _context.SaveChangesAsync();
            TempData["Success"] = "Surplus box updated successfully.";
            return RedirectToAction(nameof(MyBoxes));
        }

        await PopulateDropdownsAsync(box.FoodCategoryId, existingBox.PartnerBusinessId);
        return View(box);
    }

    // GET: SurplusBoxes/Delete/5
    // Displays a confirmation page before deleting or deactivating a surplus box.
    [Authorize(Roles = "BusinessOwner,Admin")]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();

        var box = await _context.SurplusBoxes
            .Include(b => b.FoodCategory)
            .Include(b => b.PartnerBusiness)
            .FirstOrDefaultAsync(b => b.Id == id);

        if (box == null) return NotFound();

        var userId = _userManager.GetUserId(User);
        if (!User.IsInRole("Admin") && box.PartnerBusiness?.OwnerId != userId)
        {
            return Forbid();
        }

        return View(box);
    }

    // POST: SurplusBoxes/Delete/5
    // Deletes the box if it has no reservations; otherwise deactivates it (soft delete).
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "BusinessOwner,Admin")]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var box = await _context.SurplusBoxes
            .Include(b => b.PartnerBusiness)
            .Include(b => b.PickupSlots)
                .ThenInclude(s => s.Reservations)
            .FirstOrDefaultAsync(b => b.Id == id);

        if (box == null) return NotFound();

        var userId = _userManager.GetUserId(User);
        if (!User.IsInRole("Admin") && box.PartnerBusiness?.OwnerId != userId)
        {
            return Forbid();
        }

        // Check if any pickup slot under this box has existing reservations
        bool hasReservations = box.PickupSlots.Any(s => s.Reservations.Any());

        if (hasReservations)
        {
            // Soft delete: keep data integrity by hiding the box from the marketplace
            box.IsActive = false;
            await _context.SaveChangesAsync();
            TempData["Success"] = "This box has existing reservations, so it was deactivated instead of permanently deleted.";
        }
        else
        {
            // Hard delete: safe to remove the box and its unused pickup slots
            _context.PickupSlots.RemoveRange(box.PickupSlots);
            _context.SurplusBoxes.Remove(box);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Surplus box deleted successfully.";
        }

        return RedirectToAction(nameof(MyBoxes));
    }

    // Helper method to populate category and business select lists for Create/Edit views.
    private async Task PopulateDropdownsAsync(int? selectedCategory = null, int? selectedBusiness = null)
    {
        ViewBag.FoodCategoryId = new SelectList(
            await _context.FoodCategories.OrderBy(c => c.Name).ToListAsync(),
            "Id", "Name", selectedCategory);

        var businessQuery = _context.PartnerBusinesses.AsQueryable();
        if (!User.IsInRole("Admin"))
        {
            var userId = _userManager.GetUserId(User);
            businessQuery = businessQuery.Where(p => p.OwnerId == userId);
        }

        ViewBag.PartnerBusinessId = new SelectList(
            await businessQuery.OrderBy(p => p.Name).ToListAsync(),
            "Id", "Name", selectedBusiness);
    }
}