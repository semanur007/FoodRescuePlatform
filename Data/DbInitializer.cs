using FoodRescuePlatform.Models;
using Microsoft.AspNetCore.Identity;

namespace FoodRescuePlatform.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var context = serviceProvider.GetRequiredService<ApplicationDbContext>();

        string[] roles = { "Admin", "BusinessOwner", "Consumer" };
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        // Sample Admin Account
        if (await userManager.FindByEmailAsync("admin@foodrescue.com") == null)
        {
            var admin = new ApplicationUser
            {
                UserName = "admin@foodrescue.com",
                Email = "admin@foodrescue.com",
                FullName = "System Administrator",
                EmailConfirmed = true
            };
            await userManager.CreateAsync(admin, "Admin123!");
            await userManager.AddToRoleAsync(admin, "Admin");
        }

        // Sample BusinessOwner Account
        if (await userManager.FindByEmailAsync("bakery@foodrescue.com") == null)
        {
            var owner = new ApplicationUser
            {
                UserName = "bakery@foodrescue.com",
                Email = "bakery@foodrescue.com",
                FullName = "Esentepe Bakery Owner",
                EmailConfirmed = true
            };
            await userManager.CreateAsync(owner, "Bakery123!");
            await userManager.AddToRoleAsync(owner, "BusinessOwner");
        }

        // Sample Consumer Account
        if (await userManager.FindByEmailAsync("student@foodrescue.com") == null)
        {
            var consumer = new ApplicationUser
            {
                UserName = "student@foodrescue.com",
                Email = "student@foodrescue.com",
                FullName = "Semanur Isildar",
                EmailConfirmed = true
            };
            await userManager.CreateAsync(consumer, "Student123!");
            await userManager.AddToRoleAsync(consumer, "Consumer");
        }

        if (!context.FoodCategories.Any())
        {
            context.FoodCategories.AddRange(
                new FoodCategory { Name = "Bakery & Pastries", Description = "Fresh bread, pastries, bagels, and baked goods" },
                new FoodCategory { Name = "Hot Meals", Description = "Home-cooked meals and restaurant portions" },
                new FoodCategory { Name = "Groceries & Deli", Description = "Fresh fruits, vegetables, and breakfast items" },
                new FoodCategory { Name = "Desserts & Coffee", Description = "Cakes, puddings, and cold beverages" }
            );
            await context.SaveChangesAsync();
        }
    }
}