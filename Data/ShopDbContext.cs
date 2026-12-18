using ClothingShopApi.Models;
using Microsoft.EntityFrameworkCore;

namespace ClothingShopApi.Data;

public class ShopDbContext(DbContextOptions<ShopDbContext> options)
    : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<ClothingType> ClothingTypes => Set<ClothingType>();
    public DbSet<Clothing> Clothes => Set<Clothing>();
    public DbSet<ClothingSize> ClothingSizes => Set<ClothingSize>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<User>().HasIndex(x => x.Login).IsUnique();
        model.Entity<ClothingType>().HasIndex(x => x.Name).IsUnique();
        model.Entity<ClothingSize>()
            .HasIndex(x => new { x.ClothingId, x.Letter, x.Number }).IsUnique();
        model.Entity<Order>().HasIndex(x => new { x.UserId, x.Status });
        model.Entity<OrderItem>()
            .HasIndex(x => new { x.OrderId, x.SizeId }).IsUnique();

        model.Entity<Clothing>().Property(x => x.Price).HasPrecision(10, 2);
        model.Entity<OrderItem>().Property(x => x.UnitPrice).HasPrecision(10, 2);

        // Защита от одновременного изменения заказов и остатков.
        model.Entity<ClothingSize>().Property(x => x.Stock).IsConcurrencyToken();
        model.Entity<Clothing>().Property(x => x.PurchaseCount).IsConcurrencyToken();
        model.Entity<Clothing>().Property(x => x.IsAvailable).IsConcurrencyToken();
        model.Entity<Order>().Property(x => x.Status).IsConcurrencyToken();

        model.Entity<ClothingSize>().ToTable(t =>
            t.HasCheckConstraint("CK_Stock", "Stock >= 0"));
        model.Entity<OrderItem>().ToTable(t =>
            t.HasCheckConstraint("CK_Quantity", "Quantity > 0"));
    }
}
