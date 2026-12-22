using Microsoft.EntityFrameworkCore;
using PertoPreco.BuildingBlocks.Persistence;
using PertoPreco.Supermarkets.Api.Domain;

namespace PertoPreco.Supermarkets.Api.Infrastructure;

public sealed class SupermarketsDbContext(DbContextOptions<SupermarketsDbContext> options) : DbContext(options), IMessagingDbContext
{
    public DbSet<Supermarket> Supermarkets => Set<Supermarket>();
    public DbSet<StoreUnit> Units => Set<StoreUnit>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Supermarket>(e =>
        {
            e.ToTable("supermarkets");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.Property(x => x.Cnpj).HasMaxLength(14).IsFixedLength().IsRequired();
            e.HasIndex(x => x.Cnpj).IsUnique();
            e.Property(x => x.Email).HasMaxLength(160);
            e.Property(x => x.Phone).HasMaxLength(30);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => x.Status);
            e.HasMany(x => x.Units).WithOne(u => u.Supermarket).HasForeignKey(u => u.SupermarketId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<StoreUnit>(e =>
        {
            e.ToTable("store_units");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.Property(x => x.Address).HasMaxLength(200).IsRequired();
            e.Property(x => x.City).HasMaxLength(100);
            e.Property(x => x.State).HasMaxLength(2).IsFixedLength();
            e.Property(x => x.ZipCode).HasMaxLength(8).IsFixedLength();
            e.Property(x => x.OpeningHours).HasMaxLength(120);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => new { x.Status, x.Latitude, x.Longitude });
            e.Ignore(x => x.HasValidCoordinates);
        });
        b.AddMessagingTables();
    }
}
