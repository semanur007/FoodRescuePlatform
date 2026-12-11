using FoodRescuePlatform.Data;
using FoodRescuePlatform.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FoodRescuePlatform.Controllers;

// Only users with the Admin role can access this controller
[Authorize(Roles = "Admin")]
public class FoodCategoriesController : Controller
{
    private readonly ApplicationDbContext _context;

    // Get the database context via constructor
    public FoodCategoriesController(ApplicationDbContext context)
    {
        _context = context;
    }

    // Get all categories along with their surplus boxes to list them on the page
    public async Task<IActionResult> Index()
    {
        var categories = await _context.FoodCategories
            .Include(c => c.SurplusBoxes)
            .ToListAsync();

        // Send total count and page info to the view
        ViewBag.TotalCategories = categories.Count;
        ViewData["PageInfo"] = "Manage food categories available across the platform.";

        return View(categories);
    }

    // Open the form to create a new category
    public IActionResult Create()
    {
        ViewData["FormTitle"] = "Add New Food Category";
        return View();
    }

    // Check form inputs and save the new category to the database
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Name,Description")] FoodCategory foodCategory)
    {
        // Check if a category with the same name already exists (ignoring uppercase/lowercase)
        if (!string.IsNullOrWhiteSpace(foodCategory.Name))
        {
            var normalizedName = foodCategory.Name.Trim();
            bool categoryExists = await _context.FoodCategories
                .AnyAsync(c => c.Name.ToLower() == normalizedName.ToLower());

            if (categoryExists)
            {
                ModelState.AddModelError("Name", "A category with this name already exists.");
            }
            else
            {
                foodCategory.Name = normalizedName;
            }
        }

        if (ModelState.IsValid)
        {
            _context.Add(foodCategory);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Category created successfully.";
            return RedirectToAction(nameof(Index));
        }

        ViewData["FormTitle"] = "Add New Food Category";
        return View(foodCategory);
    }

    // Find the category by ID and load the edit form
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();

        var foodCategory = await _context.FoodCategories.FindAsync(id);
        if (foodCategory == null) return NotFound();

        ViewData["FormTitle"] = "Edit Food Category";
        return View(foodCategory);
    }

    // Validate the changes and update the category in the database
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("Id,Name,Description")] FoodCategory foodCategory)
    {
        if (id != foodCategory.Id) return NotFound();

        // Make sure no other category (excluding this one) uses the same name
        if (!string.IsNullOrWhiteSpace(foodCategory.Name))
        {
            var normalizedName = foodCategory.Name.Trim();
            bool duplicateName = await _context.FoodCategories
                .AnyAsync(c => c.Id != id && c.Name.ToLower() == normalizedName.ToLower());

            if (duplicateName)
            {
                ModelState.AddModelError("Name", "Another category with this name already exists.");
            }
            else
            {
                foodCategory.Name = normalizedName;
            }
        }

        if (ModelState.IsValid)
        {
            _context.Update(foodCategory);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Category updated successfully.";
            return RedirectToAction(nameof(Index));
        }

        ViewData["FormTitle"] = "Edit Food Category";
        return View(foodCategory);
    }

    // Delete the category
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var foodCategory = await _context.FoodCategories
            .Include(c => c.SurplusBoxes)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (foodCategory != null)
        {
            // Don't allow deleting if there are still surplus boxes linked to this category
            if (foodCategory.SurplusBoxes.Any())
            {
                TempData["Error"] = "Cannot delete a category that has active surplus boxes.";
                return RedirectToAction(nameof(Index));
            }

            _context.FoodCategories.Remove(foodCategory);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Category deleted successfully.";
        }

        return RedirectToAction(nameof(Index));
    }
}