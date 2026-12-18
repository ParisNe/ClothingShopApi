using ClothingShopApi.Data;
using ClothingShopApi.Models;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace ClothingShopApi.Endpoints;

public static class OrderEndpoints
{
    public static void MapOrderEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/orders").RequireAuthorization();
        group.MapPost("/", CreateOrder);
        group.MapGet("/", GetOrders);
        group.MapGet("/buyer/{buyerId:int}", GetBuyerOrders);
        group.MapPatch("/{id:int}/status", ChangeStatus)
            .RequireAuthorization(policy => policy.RequireRole(Roles.Manager));
    }

    private static async Task<IResult> CreateOrder(CreateOrderRequest request,
        ClaimsPrincipal principal, ShopDbContext db)
    {
        if (request.Items == null || request.Items.Count == 0 ||
            request.Items.Count > 50 || request.Items.Any(x =>
                x == null || x.SizeId <= 0 || x.Quantity < 1 || x.Quantity > 1000))
            return Results.BadRequest(new { message =
                "Укажите товары, размеры и количество (1–1000)." });

        int userId = GetUserId(principal);
        if (!await db.Users.AnyAsync(x => x.Id == userId))
            return Results.Unauthorized();

        // Одинаковые размеры объединяем, чтобы проверить общий остаток.
        var requested = request.Items.Select(x => x!)
            .GroupBy(x => x.SizeId)
            .Select(g => new { SizeId = g.Key, Quantity = g.Sum(x => x.Quantity) })
            .ToList();

        var ids = requested.Select(x => x.SizeId).ToList();
        var sizes = await db.ClothingSizes.Include(x => x.Clothing)
            .Where(x => ids.Contains(x.Id)).ToListAsync();

        var order = new Order { UserId = userId, Status = "New" };

        // Сначала проверяем весь заказ, затем сохраняем изменения одной операцией.
        foreach (var item in requested)
        {
            var size = sizes.FirstOrDefault(x => x.Id == item.SizeId);
            if (size == null)
                return Results.NotFound(new { message = "Размер не найден." });
            if (!size.Clothing.IsAvailable)
                return Results.Conflict(new { message = "Товар снят с продажи." });
            if (size.Stock < item.Quantity)
                return Results.Conflict(new { message = "Недостаточно товара на складе." });
        }

        foreach (var item in requested)
        {
            var size = sizes.First(x => x.Id == item.SizeId);
            size.Stock -= item.Quantity;
            size.Clothing.PurchaseCount += item.Quantity;
            order.Items.Add(new OrderItem
            {
                Size = size,
                SizeId = size.Id,
                Quantity = item.Quantity,
                UnitPrice = size.Clothing.Price
            });
        }

        db.Orders.Add(order);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException)
        {
            return Results.Conflict(new { message = "Остатки изменились. Повторите запрос." });
        }

        return Results.Json(ToView(order), statusCode: 201);
    }

    private static async Task<IResult> GetOrders(string? status,
        ClaimsPrincipal principal, ShopDbContext db)
    {
        var query = OrderQuery(db);
        // Пользователь видит свои заказы, менеджер — все.
        if (!principal.IsInRole(Roles.Manager))
        {
            int userId = GetUserId(principal);
            query = query.Where(x => x.UserId == userId);
        }
        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalized = OrderStatuses.Normalize(status);
            if (normalized == null)
                return Results.BadRequest(new { message = "Неизвестный статус." });
            query = query.Where(x => x.Status == normalized);
        }

        var orders = await query.OrderByDescending(x => x.CreatedAt).ToListAsync();
        return Results.Ok(orders.Select(ToView));
    }

    private static async Task<IResult> GetBuyerOrders(int buyerId,
        ClaimsPrincipal principal, ShopDbContext db)
    {
        if (!principal.IsInRole(Roles.Manager) && GetUserId(principal) != buyerId)
            return Results.Forbid();
        if (!await db.Users.AnyAsync(x => x.Id == buyerId))
            return Results.NotFound(new { message = "Покупатель не найден." });

        var orders = await OrderQuery(db).Where(x => x.UserId == buyerId)
            .OrderByDescending(x => x.CreatedAt).ToListAsync();
        return Results.Ok(orders.Select(ToView));
    }

    private static async Task<IResult> ChangeStatus(int id, OrderStatusRequest request,
        ShopDbContext db)
    {
        var status = OrderStatuses.Normalize(request.Status);
        if (status == null)
            return Results.BadRequest(new { message = "Неизвестный статус.",
                allowed = OrderStatuses.All });

        var order = await db.Orders.Include(x => x.Items)
            .ThenInclude(x => x.Size).ThenInclude(x => x.Clothing)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (order == null) return Results.NotFound(new { message = "Заказ не найден." });

        if (order.Status == status) return Results.Ok(ToView(order));

        // Отменённый и завершённый заказ не открываем повторно.
        if (order.Status is "Cancelled" or "Completed")
            return Results.Conflict(new { message = "Заказ уже закрыт." });

        if (status == "Cancelled")
        {
            if (order.Status == "Shipped")
                return Results.Conflict(new { message = "Отправленный заказ нельзя отменить." });

            // При отмене неотправленного заказа возвращаем товары на склад.
            foreach (var item in order.Items)
            {
                item.Size.Stock += item.Quantity;
                item.Size.Clothing.PurchaseCount -= item.Quantity;
            }
        }

        order.Status = status;
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException)
        {
            return Results.Conflict(new { message = "Данные изменились. Повторите запрос." });
        }

        return Results.Ok(ToView(order));
    }

    private static IQueryable<Order> OrderQuery(ShopDbContext db) =>
        db.Orders.AsNoTracking().Include(x => x.Items)
            .ThenInclude(x => x.Size).ThenInclude(x => x.Clothing);

    private static int GetUserId(ClaimsPrincipal principal) =>
        int.Parse(principal.FindFirst("sub")!.Value);

    // Формируем ответ без чужих персональных данных и хешей паролей.
    private static object ToView(Order order) => new
    {
        order.Id, order.UserId, order.CreatedAt, order.Status,
        total = order.Items.Sum(x => x.UnitPrice * x.Quantity),
        items = order.Items.Select(x => new
        {
            x.SizeId, clothingId = x.Size.ClothingId,
            title = x.Size.Clothing.Title,
            size = x.Size.Letter, number = x.Size.Number,
            x.Quantity, x.UnitPrice
        })
    };
}
