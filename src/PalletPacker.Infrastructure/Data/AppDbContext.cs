using Microsoft.EntityFrameworkCore;
using PalletPacker.Core.Entities;

namespace PalletPacker.Infrastructure.Data;

public class AppDbContext : DbContext
{
    public DbSet<PalletDefinition> PalletDefinitions => Set<PalletDefinition>();
    public DbSet<Element> Elements => Set<Element>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<PalletType> PalletTypes => Set<PalletType>();

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<PalletDefinition>(entity =>
        {
            entity.Property(p => p.OwnWeightKg).HasPrecision(10, 2);
            entity.Property(p => p.MaxWeightKg).HasPrecision(10, 2);
            entity.Property(p => p.SelectionWeight).HasPrecision(10, 2);

            entity.Property(p => p.PalletTypeCode)
                .HasMaxLength(50)
                .IsRequired();

            entity.HasOne(p => p.PalletType)
                .WithMany()
                .HasForeignKey(p => p.PalletTypeCode)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Element>(entity =>
        {
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.WeightKg).HasPrecision(10, 2);
            entity.Property(e => e.Mark).HasMaxLength(100);
            entity.HasMany(e => e.AllowedPalletTypes)
                .WithMany()
                .UsingEntity<Dictionary<string, object>>(
                    "ElementAllowedPalletType",
                    right => right.HasOne<PalletType>()
                        .WithMany()
                        .HasForeignKey("PalletTypeCode"),
                    left => left.HasOne<Element>()
                        .WithMany()
                        .HasForeignKey("ElementId"),
                    join =>
                    {
                        join.ToTable("ElementAllowedPalletTypes");
                        join.HasKey("ElementId", "PalletTypeCode").IsClustered(false);
                        join.Property<string>("ElementId").HasMaxLength(450);
                        join.Property<string>("PalletTypeCode").HasMaxLength(50);
                    }
                );
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.Property(o => o.Id).ValueGeneratedNever();

            entity.HasMany(o => o.Elements)
                .WithOne()
                .HasForeignKey("OrderId");
        });

        modelBuilder.Entity<PalletType>(entity =>
        {
            entity.HasKey(p => p.Code);
            entity.Property(p => p.Code).HasMaxLength(50);
            entity.Property(p => p.DisplayName).HasMaxLength(100).IsRequired();

            entity.HasData(
                PalletTypeCatalog.DisplayNames
                .Select(pair => new PalletType
                {
                    Code = pair.Key,
                    DisplayName = pair.Value
                })
                .ToArray()
             );
        });
    }
}
