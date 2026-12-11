using FoodRescuePlatform.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FoodRescuePlatform.Data;

// Seeds initial roles, demo accounts, categories, businesses, surplus boxes, and pickup slots
public static class DbInitializer
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var context = serviceProvider.GetRequiredService<ApplicationDbContext>();

        // Apply any pending EF Core migrations automatically so the database works out-of-the-box
        await context.Database.MigrateAsync();

        // Ensure the three application roles exist
        string[] roles = { "Admin", "BusinessOwner", "Consumer" };
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        // Seed Sample Admin Account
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

        // Seed Sample BusinessOwner Account
        var owner = await userManager.FindByEmailAsync("bakery@foodrescue.com");
        if (owner == null)
        {
            owner = new ApplicationUser
            {
                UserName = "bakery@foodrescue.com",
                Email = "bakery@foodrescue.com",
                FullName = "Esentepe Bakery Owner",
                EmailConfirmed = true
            };
            await userManager.CreateAsync(owner, "Bakery123!");
            await userManager.AddToRoleAsync(owner, "BusinessOwner");
        }

        // Seed Sample Consumer Account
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

        // Seed Default Food Categories (idempotent check)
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

        // Seed Approved Partner Businesses linked to the sample BusinessOwner
        if (!context.PartnerBusinesses.Any())
        {
            context.PartnerBusinesses.AddRange(
                new PartnerBusiness
                {
                    Name = "Esentepe Artisan Bakery",
                    District = "Serdivan",
                    Address = "Esentepe Campus Road No: 12, Serdivan",
                    Phone = "0264 555 0101",
                    IsApproved = true,
                    OwnerId = owner.Id
                },
                new PartnerBusiness
                {
                    Name = "Serdivan Fresh Kitchen",
                    District = "Serdivan",
                    Address = "Baglar Street No: 45, Serdivan",
                    Phone = "0264 555 0202",
                    IsApproved = true,
                    OwnerId = owner.Id
                },
                new PartnerBusiness
                {
                    Name = "Sakarya Green Market",
                    District = "Adapazari",
                    Address = "Cark Avenue No: 88, Adapazari",
                    Phone = "0264 555 0303",
                    IsApproved = true,
                    OwnerId = owner.Id
                }
            );
            await context.SaveChangesAsync();
        }

        // Seed 9 Sample Surplus Boxes and dynamic Pickup Slots across businesses and categories
        if (!context.SurplusBoxes.Any())
        {
            var bakery = await context.PartnerBusinesses.FirstOrDefaultAsync(b => b.Name == "Esentepe Artisan Bakery");
            var kitchen = await context.PartnerBusinesses.FirstOrDefaultAsync(b => b.Name == "Serdivan Fresh Kitchen");
            var market = await context.PartnerBusinesses.FirstOrDefaultAsync(b => b.Name == "Sakarya Green Market");

            var catBakery = await context.FoodCategories.FirstOrDefaultAsync(c => c.Name == "Bakery & Pastries");
            var catMeals = await context.FoodCategories.FirstOrDefaultAsync(c => c.Name == "Hot Meals");
            var catGroceries = await context.FoodCategories.FirstOrDefaultAsync(c => c.Name == "Groceries & Deli");
            var catDesserts = await context.FoodCategories.FirstOrDefaultAsync(c => c.Name == "Desserts & Coffee");

            if (bakery != null && kitchen != null && market != null &&
                catBakery != null && catMeals != null && catGroceries != null && catDesserts != null)
            {
                var boxes = new List<SurplusBox>
                {
                    new SurplusBox
                    {
                        Title = "Evening Bakery Surprise Box",
                        Description = "Assorted fresh sourdough bread, simit, and savory pastries from today's bake.",
                        OriginalPrice = 180m,
                        DiscountedPrice = 75m,
                        StockQuantity = 6,
                        IsActive = true,
                        FoodCategoryId = catBakery.Id,
                        PartnerBusinessId = bakery.Id
                    },
                    new SurplusBox
                    {
                        Title = "Sweet Pastry & Coffee Box",
                        Description = "A mix of butter croissants, chocolate muffins, and slices of daily cake.",
                        OriginalPrice = 220m,
                        DiscountedPrice = 95m,
                        StockQuantity = 4,
                        IsActive = true,
                        FoodCategoryId = catDesserts.Id,
                        PartnerBusinessId = bakery.Id
                    },
                    new SurplusBox
                    {
                        Title = "Artisan Bread & Bagel Bundle",
                        Description = "Whole wheat loaves, sesame bagels, and soft rolls baked this morning.",
                        OriginalPrice = 140m,
                        DiscountedPrice = 60m,
                        StockQuantity = 7,
                        IsActive = true,
                        FoodCategoryId = catBakery.Id,
                        PartnerBusinessId = bakery.Id
                    },
                    new SurplusBox
                    {
                        Title = "Chef's Home-Cooked Dinner Box",
                        Description = "Two warm home-style main dish portions with rice and seasonal salad.",
                        OriginalPrice = 260m,
                        DiscountedPrice = 110m,
                        StockQuantity = 5,
                        IsActive = true,
                        FoodCategoryId = catMeals.Id,
                        PartnerBusinessId = kitchen.Id
                    },
                    new SurplusBox
                    {
                        Title = "Student Lunch Saver Pack",
                        Description = "Hot lentil soup, pasta or rice bowl, and a side of fresh yogurt.",
                        OriginalPrice = 190m,
                        DiscountedPrice = 85m,
                        StockQuantity = 8,
                        IsActive = true,
                        FoodCategoryId = catMeals.Id,
                        PartnerBusinessId = kitchen.Id
                    },
                    new SurplusBox
                    {
                        Title = "Evening Meze & Salad Box",
                        Description = "Selection of daily olive oil dishes, hummus, and fresh garden salads.",
                        OriginalPrice = 210m,
                        DiscountedPrice = 90m,
                        StockQuantity = 3,
                        IsActive = true,
                        FoodCategoryId = catMeals.Id,
                        PartnerBusinessId = kitchen.Id
                    },
                    new SurplusBox
                    {
                        Title = "Fresh Produce & Fruit Bag",
                        Description = "Seasonal apples, oranges, tomatoes, and leafy greens ready to cook.",
                        OriginalPrice = 150m,
                        DiscountedPrice = 65m,
                        StockQuantity = 9,
                        IsActive = true,
                        FoodCategoryId = catGroceries.Id,
                        PartnerBusinessId = market.Id
                    },
                    new SurplusBox
                    {
                        Title = "Breakfast Deli Surprise Pack",
                        Description = "Assorted white cheese, olives, honey, and fresh breakfast spreads.",
                        OriginalPrice = 240m,
                        DiscountedPrice = 105m,
                        StockQuantity = 5,
                        IsActive = true,
                        FoodCategoryId = catGroceries.Id,
                        PartnerBusinessId = market.Id
                    },
                    new SurplusBox
                    {
                        Title = "Dessert & Cold Brew Treat Box",
                        Description = "Daily milk puddings, tiramisu cups, and bottled cold coffee.",
                        OriginalPrice = 200m,
                        DiscountedPrice = 85m,
                        StockQuantity = 4,
                        IsActive = true,
                        FoodCategoryId = catDesserts.Id,
                        PartnerBusinessId = market.Id
                    }
                };

                context.SurplusBoxes.AddRange(boxes);
                await context.SaveChangesAsync();

                // Generate two pickup windows (today and tomorrow) for each seeded box
                var slots = new List<PickupSlot>();
                foreach (var box in boxes)
                {
                    slots.Add(new PickupSlot
                    {
                        SurplusBoxId = box.Id,
                        PickupDate = DateTime.Today,
                        StartTime = new TimeSpan(19, 0, 0),
                        EndTime = new TimeSpan(21, 0, 0)
                    });
                    slots.Add(new PickupSlot
                    {
                        SurplusBoxId = box.Id,
                        PickupDate = DateTime.Today.AddDays(1),
                        StartTime = new TimeSpan(18, 30, 0),
                        EndTime = new TimeSpan(20, 30, 0)
                    });
                }

                context.PickupSlots.AddRange(slots);
                await context.SaveChangesAsync();
            }
        }
        // Ensure pickup slots are never in the past during demos
        var expiredSlots = await context.PickupSlots
            .Where(s => s.PickupDate < DateTime.Today)
            .ToListAsync();

        if (expiredSlots.Any())
        {
            foreach (var slot in expiredSlots)
            {
                slot.PickupDate = DateTime.Today.AddDays(1);
            }
            await context.SaveChangesAsync();
    }
}
}