using FoodRescuePlatform.Data;
using FoodRescuePlatform.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FoodRescuePlatform.Controllers;

// Authorization: Only users with the Admin role can access category management
[Authorize(Roles = "Admin")]
public class FoodCategoriesController : Controller
{
    private readonly ApplicationDbContext _context;

    // Dependency Injection: Receives the EF Core database context
    public FoodCategoriesController(ApplicationDbContext context)
    {
        _context = context;
    }

    // READ (List): Retrieves all categories and their linked surplus boxes
    public async Task<IActionResult> Index()
    {
        var categories = await _context.FoodCategories
            .Include(c => c.SurplusBoxes)
            .ToListAsync();

        // Pass summary statistics to the View using ViewBag and ViewData
        ViewBag.TotalCategories = categories.Count;
        ViewData["PageInfo"] = "Manage food categories available across the platform.";

        return View(categories);
    }

    // CREATE (GET): Renders the form for adding a new food category
    public IActionResult Create()
    {
        ViewData["FormTitle"] = "Add New Food Category";
        return View();
    }

    // CREATE (POST): Validates form inputs and inserts a new category into SQLite
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Name,Description")] FoodCategory foodCategory)
    {
        // Custom server-side validation to prevent duplicate category names safely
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

    // UPDATE (GET): Loads an existing category by ID into the edit form
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();

        var foodCategory = await _context.FoodCategories.FindAsync(id);
        if (foodCategory == null) return NotFound();

        ViewData["FormTitle"] = "Edit Food Category";
        return View(foodCategory);
    }

    // UPDATE (POST): Validates and saves changes to an existing category
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("Id,Name,Description")] FoodCategory foodCategory)
    {
        if (id != foodCategory.Id) return NotFound();

        // Ensure no other record uses the same category name safely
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

    // DELETE (POST): Removes a category if no surplus boxes are assigned to it
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var foodCategory = await _context.FoodCategories
            .Include(c => c.SurplusBoxes)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (foodCategory != null)
        {
            // Referential integrity check: block deletion if related surplus boxes exist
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