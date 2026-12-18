using ClothingShopApi.Data;
using ClothingShopApi.Models;
using Microsoft.EntityFrameworkCore;

namespace ClothingShopApi.Endpoints;

public static class ClothingEndpoints
{
    public static void MapClothingEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/clothes");
        group.MapGet("/", GetClothes);
        group.MapPatch("/{id:int}/sizes/{sizeId:int}/stock", ChangeStock)
            .RequireAuthorization(policy => policy.RequireRole(Roles.Manager));
        group.MapPatch("/{id:int}/availability", ChangeAvailability)
            .RequireAuthorization(policy => policy.RequireRole(Roles.Manager));
    }

    private static async Task<IResult> GetClothes(ShopDbContext db, string? search)
    {
        var clothes = await db.Clothes.AsNoTracking()
            .Include(x => x.Type).Include(x => x.Sizes)
            .OrderBy(x => x.Id).ToListAsync();

        // Поиск без учёта регистра, в том числе по русским буквам.
        if (!string.IsNullOrWhiteSpace(search))
            clothes = clothes.Where(x => x.Title.Contains(search.Trim(),
                StringComparison.OrdinalIgnoreCase)).ToList();

        return Results.Ok(clothes.Select(x => new
        {
            x.Id, x.Title, x.Price, x.Description, x.PurchaseCount,
            type = x.Type.Name, x.IsAvailable,
            sizes = x.Sizes.OrderBy(s => s.Id).Select(s => new
            {
                s.Id, s.Letter, s.Number, s.Stock
            })
        }));
    }

    private static async Task<IResult> ChangeStock(int id, int sizeId,
        StockRequest request, ShopDbContext db)
    {
        if (request.Stock is null or < 0 or > 1000000)
            return Results.BadRequest(new { message = "Некорректный остаток." });

        var size = await db.ClothingSizes.FirstOrDefaultAsync(x =>
            x.ClothingId == id && x.Id == sizeId);
        if (size == null) return Results.NotFound(new { message = "Размер не найден." });

        size.Stock = request.Stock.Value;
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException)
        {
            return Results.Conflict(new { message = "Остаток изменился. Повторите запрос." });
        }

        return Results.Ok(new { size.Id, size.ClothingId, size.Stock });
    }

    private static async Task<IResult> ChangeAvailability(int id,
        AvailabilityRequest request, ShopDbContext db)
    {
        if (request.IsAvailable == null)
            return Results.BadRequest(new { message = "Укажите isAvailable." });

        var clothing = await db.Clothes.FindAsync(id);
        if (clothing == null) return Results.NotFound(new { message = "Товар не найден." });

        clothing.IsAvailable = request.IsAvailable.Value;
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException)
        {
            return Results.Conflict(new { message = "Товар изменился. Повторите запрос." });
        }
        return Results.Ok(new { clothing.Id, clothing.IsAvailable });
    }
}
