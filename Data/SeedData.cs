using ClothingShopApi.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ClothingShopApi.Data;

public static class SeedData
{
    public static async Task InitializeAsync(WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();

        // Схема создаётся в SSMS скриптом ClothingShop.sql.

        // Тестовые товары добавляются один раз.
        if (!await db.Clothes.AnyAsync())
        {
            var tshirt = new ClothingType { Name = "Футболка" };
            var hoodie = new ClothingType { Name = "Худи" };
            db.Clothes.AddRange(
                new Clothing
                {
                    Title = "Белая футболка", Price = 1290,
                    Description = "Хлопковая футболка свободного кроя.",
                    Type = tshirt,
                    Sizes = [
                        new() { Letter = "S", Number = 44, Stock = 10 },
                        new() { Letter = "M", Number = 46, Stock = 20 },
                        new() { Letter = "L", Number = 48, Stock = 15 }
                    ]
                },
                new Clothing
                {
                    Title = "Чёрная футболка", Price = 1490,
                    Description = "Базовая футболка чёрного цвета.",
                    Type = tshirt,
                    Sizes = [
                        new() { Letter = "M", Number = 46, Stock = 12 },
                        new() { Letter = "L", Number = 48, Stock = 8 }
                    ]
                },
                new Clothing
                {
                    Title = "Серое худи", Price = 2990,
                    Description = "Тёплое худи с капюшоном.",
                    Type = hoodie,
                    Sizes = [
                        new() { Letter = "M", Number = 46, Stock = 6 },
                        new() { Letter = "XL", Number = 50, Stock = 5 }
                    ]
                }
            );
            await db.SaveChangesAsync();
        }

        // Менеджер создаётся при первом запуске, не через регистрацию.
        if (!await db.Users.AnyAsync(x => x.Role == Roles.Manager))
        {
            string login = app.Configuration["Seed:ManagerLogin"]?
                .Trim().ToLowerInvariant() ?? "manager";
            string? password = app.Configuration["Seed:ManagerPassword"];

            // Фиксированный учебный пароль разрешён только в Development.
            if (app.Environment.IsDevelopment() && string.IsNullOrEmpty(password))
                password = "ManagerDemo123!";

            if (string.IsNullOrWhiteSpace(password) || password.Length < 12)
                throw new InvalidOperationException(
                    "Задайте Seed__ManagerPassword (от 12 символов).");

            if (await db.Users.AnyAsync(x => x.Login == login))
                throw new InvalidOperationException("Логин менеджера уже занят.");

            var manager = new User
            {
                Login = login, Phone = "+70000000000",
                Address = "Учебный адрес", Role = Roles.Manager
            };
            manager.PasswordHash = hasher.HashPassword(manager, password);
            db.Users.Add(manager);
            await db.SaveChangesAsync();
        }
    }
}
