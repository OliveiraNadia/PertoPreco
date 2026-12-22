using Microsoft.EntityFrameworkCore;
using PertoPreco.BuildingBlocks.Persistence;
using PertoPreco.PricesOffers.Api.Domain;

namespace PertoPreco.PricesOffers.Api.Infrastructure;

public sealed class PricesDbContext(DbContextOptions<PricesDbContext> options) : DbContext(options), IMessagingDbContext
{
    public DbSet<Price> Prices => Set<Price>();
    public DbSet<PriceHistory> PriceHistory => Set<PriceHistory>();
    public DbSet<ProductReference> ProductReferences => Set<ProductReference>();
    public DbSet<UnitReference> UnitReferences => Set<UnitReference>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<ProductReference>(e =>
        {
            e.ToTable("product_references");
            e.HasKey(x => x.ProductId);
            e.Property(x => x.Name).HasMaxLength(150);
            e.Property(x => x.Brand).HasMaxLength(80);
            e.Property(x => x.Ean).HasMaxLength(14);
            e.Property(x => x.Packaging).HasMaxLength(30);
        });
        b.Entity<UnitReference>(e =>
        {
            e.ToTable("unit_references");
            e.HasKey(x => x.UnitId);
            e.Property(x => x.SupermarketName).HasMaxLength(120);
            e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.City).HasMaxLength(100);
            e.HasIndex(x => x.SupermarketId);
            e.Ignore(x => x.Active);
        });
        b.Entity<Price>(e =>
        {
            e.ToTable("prices");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Amount).HasPrecision(10, 2);
            e.Property(x => x.RegularAmount).HasPrecision(10, 2);
            e.Property(x => x.OfferTitle).HasMaxLength(120);
            e.Property(x => x.ReviewReason).HasMaxLength(300);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Unit).WithMany().HasForeignKey(x => x.UnitId).OnDelete(DeleteBehavior.Restrict);
            // Only one non-inactive price per product and store unit.
            e.HasIndex(x => new { x.ProductId, x.UnitId }).IsUnique().HasFilter("\"Status\" <> 'Inactive'");
            e.HasIndex(x => new { x.Status, x.ValidUntil });
            e.HasIndex(x => new { x.IsOffer, x.Status });
            e.HasMany(x => x.History).WithOne().HasForeignKey(h => h.PriceId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<PriceHistory>(e =>
        {
            e.ToTable("price_history");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Amount).HasPrecision(10, 2);
            e.Property(x => x.RegularAmount).HasPrecision(10, 2);
            e.Property(x => x.ChangeType).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => new { x.PriceId, x.ChangedAt });
        });
        b.AddMessagingTables();
    }
}
