namespace ClothingShopApi.Models;

// DTO: только те поля, которые клиент может передать серверу.
public record RegisterRequest(string? Login, string? Password,
    string? Phone, string? Address);
public record LoginRequest(string? Login, string? Password);
public record CreateOrderRequest(List<CreateOrderItem?>? Items);
public record CreateOrderItem(int SizeId, int Quantity);
public record OrderStatusRequest(string? Status);
public record StockRequest(int? Stock);
public record AvailabilityRequest(bool? IsAvailable);
