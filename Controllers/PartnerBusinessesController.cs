using FoodRescuePlatform.Data;
using FoodRescuePlatform.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FoodRescuePlatform.Controllers;

// Manages partner businesses (restaurants, bakeries, cafes) across the platform
public class PartnerBusinessesController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    // Constructor injection for database context and Identity user manager
    public PartnerBusinessesController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    // READ (List): Displays all partner businesses with optional district/name search
    [AllowAnonymous]
    public async Task<IActionResult> Index(string? searchString)
    {
        var query = _context.PartnerBusinesses
            .Include(b => b.Owner)
            .Include(b => b.SurplusBoxes)
            .Include(b => b.Reviews)
            .AsQueryable();

        // Filter businesses by name or district if a search keyword is entered
        if (!string.IsNullOrWhiteSpace(searchString))
        {
            string keyword = searchString.Trim().ToLower();
            query = query.Where(b => b.Name.ToLower().Contains(keyword) || b.District.ToLower().Contains(keyword));
        }

        var businesses = await query.ToListAsync();

        // Pass summary metadata to the View using ViewBag and ViewData
        ViewBag.TotalBusinesses = businesses.Count;
        ViewBag.CurrentFilter = searchString;
        ViewData["PageInfo"] = "Explore partner bakeries, cafes, and restaurants rescuing surplus food.";

        return View(businesses);
    }

    // READ (Details): Shows detailed information for a specific business
    [AllowAnonymous]
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();

        var business = await _context.PartnerBusinesses
            .Include(b => b.Owner)
            .Include(b => b.SurplusBoxes)
            .Include(b => b.Reviews)
            .FirstOrDefaultAsync(b => b.Id == id);

        if (business == null) return NotFound();

        return View(business);
    }

    // CREATE (GET): Renders the form to register a new partner business
    [Authorize(Roles = "Admin,BusinessOwner")]
    public IActionResult Create()
    {
        ViewData["FormTitle"] = "Register Partner Business";
        return View();
    }

    // CREATE (POST): Validates inputs and links the new business to the logged-in user
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,BusinessOwner")]
    public async Task<IActionResult> Create([Bind("Name,District,Address,Phone")] PartnerBusiness partnerBusiness)
    {
        // Assign the currently logged-in user as the owner of the business
        var currentUserId = _userManager.GetUserId(User);
        if (string.IsNullOrEmpty(currentUserId)) return Challenge();

        partnerBusiness.OwnerId = currentUserId;
        partnerBusiness.IsApproved = true;

        // Clear model binding validation errors for server-assigned navigation/FK properties
        ModelState.Remove("OwnerId");
        ModelState.Remove("Owner");

        if (ModelState.IsValid)
        {
            _context.Add(partnerBusiness);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Partner business created successfully.";
            return RedirectToAction(nameof(Index));
        }

        ViewData["FormTitle"] = "Register Partner Business";
        return View(partnerBusiness);
    }

    // UPDATE (GET): Loads an existing business into the edit form
    [Authorize(Roles = "Admin,BusinessOwner")]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();

        var business = await _context.PartnerBusinesses.FindAsync(id);
        if (business == null) return NotFound();

        // Ensure only the business owner or an Admin can edit this record
        var currentUserId = _userManager.GetUserId(User);
        if (!User.IsInRole("Admin") && business.OwnerId != currentUserId)
        {
            return Forbid();
        }

        ViewData["FormTitle"] = "Edit Partner Business";
        return View(business);
    }

    // UPDATE (POST): Validates and saves updated business details
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,BusinessOwner")]
    public async Task<IActionResult> Edit(int id, [Bind("Id,Name,District,Address,Phone,IsApproved")] PartnerBusiness formModel)
    {
        if (id != formModel.Id) return NotFound();

        var existingBusiness = await _context.PartnerBusinesses.FindAsync(id);
        if (existingBusiness == null) return NotFound();

        // Authorization check: block unauthorized users from modifying other owners' businesses
        var currentUserId = _userManager.GetUserId(User);
        if (!User.IsInRole("Admin") && existingBusiness.OwnerId != currentUserId)
        {
            return Forbid();
        }

        // Clear model binding validation errors for properties not bound from the edit form
        ModelState.Remove("OwnerId");
        ModelState.Remove("Owner");

        if (ModelState.IsValid)
        {
            existingBusiness.Name = formModel.Name;
            existingBusiness.District = formModel.District;
            existingBusiness.Address = formModel.Address;
            existingBusiness.Phone = formModel.Phone;

            // Only Admin users can change the approval status
            if (User.IsInRole("Admin"))
            {
                existingBusiness.IsApproved = formModel.IsApproved;
            }

            _context.Update(existingBusiness);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Partner business updated successfully.";
            return RedirectToAction(nameof(Index));
        }

        ViewData["FormTitle"] = "Edit Partner Business";
        return View(formModel);
    }

    // DELETE (POST): Deletes a business only if it has no linked surplus boxes or reviews
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,BusinessOwner")]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var business = await _context.PartnerBusinesses
            .Include(b => b.SurplusBoxes)
            .Include(b => b.Reviews)
            .FirstOrDefaultAsync(b => b.Id == id);

        if (business == null) return NotFound();

        // Verify ownership before deletion
        var currentUserId = _userManager.GetUserId(User);
        if (!User.IsInRole("Admin") && business.OwnerId != currentUserId)
        {
            return Forbid();
        }

        // Referential integrity check: block deletion if related boxes or reviews exist
        if (business.SurplusBoxes.Any() || business.Reviews.Any())
        {
            TempData["Error"] = "Cannot delete a business that has active surplus boxes or customer reviews.";
            return RedirectToAction(nameof(Index));
        }

        _context.PartnerBusinesses.Remove(business);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Partner business deleted successfully.";
        return RedirectToAction(nameof(Index));
    }
}