using Microsoft.EntityFrameworkCore;
using Shop.App.Models;

namespace Shop.App.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Product> Products => Set<Product>();
    public DbSet<CategoryDiscount> CategoryDiscounts => Set<CategoryDiscount>();
    public DbSet<IpAccessRecord> IpAccessRecords => Set<IpAccessRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Product>(e =>
        {
            e.HasKey(p => p.Sku);
            e.Property(p => p.Price).HasPrecision(18, 2);
            e.HasIndex(p => p.Category);
        });

        modelBuilder.Entity<CategoryDiscount>(e =>
        {
            e.HasKey(e => e.Category);
        });

        modelBuilder.Entity<IpAccessRecord>(e =>
        {
            e.HasKey(e => e.Ip);
        });
    }
}
