using Microsoft.EntityFrameworkCore;
using PertoPreco.BuildingBlocks.Persistence;
using PertoPreco.ShoppingLists.Api.Domain;

namespace PertoPreco.ShoppingLists.Api.Infrastructure;

public sealed class ShoppingListsDbContext(DbContextOptions<ShoppingListsDbContext> options) : DbContext(options), IMessagingDbContext
{
    public DbSet<ShoppingList> ShoppingLists => Set<ShoppingList>();
    public DbSet<ShoppingListItem> Items => Set<ShoppingListItem>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<ShoppingList>(e =>
        {
            e.ToTable("shopping_lists");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.OwnerName).HasMaxLength(100);
            e.HasMany(x => x.Items).WithOne().HasForeignKey(i => i.ShoppingListId).OnDelete(DeleteBehavior.Cascade);
            e.Navigation(x => x.Items).AutoInclude();
        });
        b.Entity<ShoppingListItem>(e =>
        {
            e.ToTable("shopping_list_items");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.ProductName).HasMaxLength(150);
            e.Property(x => x.Brand).HasMaxLength(80);
            e.Property(x => x.Packaging).HasMaxLength(30);
            e.HasIndex(x => new { x.ShoppingListId, x.ProductId }).IsUnique();
            e.HasIndex(x => x.ProductId);
        });
        b.AddMessagingTables();
    }
}
