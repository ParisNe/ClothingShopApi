using System.Text.Json.Serialization;

namespace ClothingShopApi.Models;

public static class Roles
{
    public const string User = "User";
    public const string Manager = "Manager";
}

public static class OrderStatuses
{
    public static readonly string[] All =
        ["New", "Processing", "Shipped", "Completed", "Cancelled"];

    public static string? Normalize(string? value) =>
        All.FirstOrDefault(x => string.Equals(x, value?.Trim(),
            StringComparison.OrdinalIgnoreCase));
}

public class User
{
    public int Id { get; set; }
    public string Phone { get; set; } = "";
    public string Address { get; set; } = "";
    public string Login { get; set; } = "";

    [JsonIgnore]
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = Roles.User;
    public List<Order> Orders { get; set; } = [];
}

public class ClothingType
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public List<Clothing> Clothes { get; set; } = [];
}

public class Clothing
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public decimal Price { get; set; }
    public string Description { get; set; } = "";
    public int PurchaseCount { get; set; }
    public bool IsAvailable { get; set; } = true;
    public int TypeId { get; set; }
    public ClothingType Type { get; set; } = null!;
    public List<ClothingSize> Sizes { get; set; } = [];
}

public class ClothingSize
{
    public int Id { get; set; }
    public string Letter { get; set; } = "";
    public int Number { get; set; }
    public int Stock { get; set; }
    public int ClothingId { get; set; }
    public Clothing Clothing { get; set; } = null!;
}

public class Order
{
    public int Id { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string Status { get; set; } = "New";
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public List<OrderItem> Items { get; set; } = [];
}

public class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public int SizeId { get; set; }
    public ClothingSize Size { get; set; } = null!;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}
