using Microsoft.EntityFrameworkCore;
using PertoPreco.BuildingBlocks.Persistence;
using PertoPreco.Products.Api.Domain;

namespace PertoPreco.Products.Api.Infrastructure;

public sealed class ProductsDbContext(DbContextOptions<ProductsDbContext> options) : DbContext(options), IMessagingDbContext
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Category>(e =>
        {
            e.ToTable("categories");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Name).HasMaxLength(80).IsRequired();
            e.HasIndex(x => x.Name).IsUnique();
        });
        b.Entity<Product>(e =>
        {
            e.ToTable("products");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Name).HasMaxLength(150).IsRequired();
            e.Property(x => x.Brand).HasMaxLength(80).IsRequired();
            e.Property(x => x.Ean).HasMaxLength(14).IsRequired();
            e.HasIndex(x => x.Ean).IsUnique();
            e.Property(x => x.PackageSize).HasPrecision(10, 3);
            e.Property(x => x.PackageUnit).HasConversion<string>().HasMaxLength(5);
            e.Property(x => x.Description).HasMaxLength(500);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => new { x.Status, x.Name });
            e.HasIndex(x => x.Brand);
            e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.Ignore(x => x.Packaging);
        });
        b.AddMessagingTables();
    }
}
