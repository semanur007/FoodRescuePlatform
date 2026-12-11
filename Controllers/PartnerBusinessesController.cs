using FoodRescuePlatform.Data;
using FoodRescuePlatform.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FoodRescuePlatform.Controllers;

// Controller for managing partner businesses like restaurants, bakeries, and cafes
public class PartnerBusinessesController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    // Get the database context and user manager through the constructor
    public PartnerBusinessesController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    // Get all partner businesses and filter them if the user searched for something
    [AllowAnonymous]
    public async Task<IActionResult> Index(string? searchString)
    {
        var query = _context.PartnerBusinesses
            .Include(b => b.Owner)
            .Include(b => b.SurplusBoxes)
            .Include(b => b.Reviews)
            .AsQueryable();

        // Search by business name or district (ignoring uppercase/lowercase)
        if (!string.IsNullOrWhiteSpace(searchString))
        {
            string keyword = searchString.Trim().ToLower();
            query = query.Where(b => b.Name.ToLower().Contains(keyword) || b.District.ToLower().Contains(keyword));
        }

        var businesses = await query.ToListAsync();

        // Send total count, current search term, and page info to the view
        ViewBag.TotalBusinesses = businesses.Count;
        ViewBag.CurrentFilter = searchString;
        ViewData["PageInfo"] = "Explore partner bakeries, cafes, and restaurants rescuing surplus food.";

        return View(businesses);
    }

    // Show the details page for a single business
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

    // Open the form to add a new partner business
    [Authorize(Roles = "Admin,BusinessOwner")]
    public IActionResult Create()
    {
        ViewData["FormTitle"] = "Register Partner Business";
        return View();
    }

    // Check the form inputs and save the new business for the logged-in user
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,BusinessOwner")]
    public async Task<IActionResult> Create([Bind("Name,District,Address,Phone")] PartnerBusiness partnerBusiness)
    {
        // Set the currently logged-in user as the owner
        var currentUserId = _userManager.GetUserId(User);
        if (string.IsNullOrEmpty(currentUserId)) return Challenge();

        partnerBusiness.OwnerId = currentUserId;
        partnerBusiness.IsApproved = true;

        // Remove validation checks for OwnerId and Owner since we set them manually here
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

    // Find the business by ID and open the edit form
    [Authorize(Roles = "Admin,BusinessOwner")]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();

        var business = await _context.PartnerBusinesses.FindAsync(id);
        if (business == null) return NotFound();

        // Make sure only the owner of this business or an Admin can edit it
        var currentUserId = _userManager.GetUserId(User);
        if (!User.IsInRole("Admin") && business.OwnerId != currentUserId)
        {
            return Forbid();
        }

        ViewData["FormTitle"] = "Edit Partner Business";
        return View(business);
    }

    // Validate the changes and update the business in the database
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,BusinessOwner")]
    public async Task<IActionResult> Edit(int id, [Bind("Id,Name,District,Address,Phone,IsApproved")] PartnerBusiness formModel)
    {
        if (id != formModel.Id) return NotFound();

        var existingBusiness = await _context.PartnerBusinesses.FindAsync(id);
        if (existingBusiness == null) return NotFound();

        // Check if the current user is allowed to edit this business
        var currentUserId = _userManager.GetUserId(User);
        if (!User.IsInRole("Admin") && existingBusiness.OwnerId != currentUserId)
        {
            return Forbid();
        }

        // Ignore validation for OwnerId and Owner because they aren't in the edit form
        ModelState.Remove("OwnerId");
        ModelState.Remove("Owner");

        if (ModelState.IsValid)
        {
            existingBusiness.Name = formModel.Name;
            existingBusiness.District = formModel.District;
            existingBusiness.Address = formModel.Address;
            existingBusiness.Phone = formModel.Phone;

            // Only Admins are allowed to change the approval status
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

    // Delete the business if it doesn't have any active boxes or reviews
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

        // Make sure only the owner or an Admin can delete this business
        var currentUserId = _userManager.GetUserId(User);
        if (!User.IsInRole("Admin") && business.OwnerId != currentUserId)
        {
            return Forbid();
        }

        // Don't allow deleting if there are still surplus boxes or reviews linked to this business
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