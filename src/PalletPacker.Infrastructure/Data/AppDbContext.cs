using Microsoft.EntityFrameworkCore;
using PalletPacker.Core.Entities;

namespace PalletPacker.Infrastructure.Data;

public class AppDbContext : DbContext
{
    public DbSet<PalletDefinition> PalletDefinitions => Set<PalletDefinition>();
    public DbSet<Element> Elements => Set<Element>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<PalletType> PalletTypes => Set<PalletType>();
    public DbSet<PackingPlan> PackingPlans => Set<PackingPlan>();
    public DbSet<PackedPallet> PackedPallets => Set<PackedPallet>();
    public DbSet<PackedPlanElement> PackedElements => Set<PackedPlanElement>();
    public DbSet<UnpackedPlanElement> UnpackedPlanElements => Set<UnpackedPlanElement>();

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

        modelBuilder.Entity<PackingPlan>(entity =>
        {
            entity.HasKey(plan => plan.PackingPlanId);
            entity.Property(plan => plan.OrderId).HasMaxLength(450).IsRequired();
            entity.Property(plan => plan.MaxPackedPalletWeightKg).HasPrecision(10, 2);
            entity.Property(plan => plan.MaxStackedElementWeightKg).HasPrecision(10, 2);
            entity.Property(plan => plan.MaxTotalStackedElementOverhangPercent).HasPrecision(10, 2);
            entity.Property(plan => plan.MaxStackWeightPercentOfElementOwnWeight).HasPrecision(10, 2);
            entity.Property(plan => plan.MaxHeightWidthFactor).HasPrecision(10, 2);
            entity.Property(plan => plan.MaxRotationWeightKg).HasPrecision(10, 2);
            entity.HasOne(plan => plan.Order)
                .WithMany()
                .HasForeignKey(plan => plan.OrderId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PackedPallet>(entity =>
        {
            entity.HasKey(pallet => pallet.PackedPalletId);
            entity.Property(pallet => pallet.PalletDefinitionName).IsRequired();
            entity.Property(pallet => pallet.PalletTypeCode).HasMaxLength(50).IsRequired();
            entity.Property(pallet => pallet.PalletTypeDisplayName).HasMaxLength(100).IsRequired();
            entity.Property(pallet => pallet.PlacementDirectionCode).HasMaxLength(20).IsRequired();
            entity.Property(pallet => pallet.PalletOwnWeightKg).HasPrecision(10, 2);
            entity.Property(pallet => pallet.TotalWeightKg).HasPrecision(10, 2);
            entity.HasOne(pallet => pallet.PackingPlan)
                .WithMany(plan => plan.Pallets)
                .HasForeignKey(pallet => pallet.PackingPlanId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(pallet => pallet.PalletDefinition)
                .WithMany()
                .HasForeignKey(pallet => pallet.PalletDefinitionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PackedPlanElement>(entity =>
        {
            entity.HasKey(element => element.PackedElementId);
            entity.Property(element => element.ElementId).HasMaxLength(450).IsRequired();
            entity.Property(element => element.PlacementStatusCode).HasMaxLength(20).IsRequired();
            entity.Property(element => element.PlacementDirectionCode).HasMaxLength(20);
            entity.HasIndex(element => new { element.PackedPalletId, element.ElementId }).IsUnique();
            entity.HasOne(element => element.PackedPallet)
                .WithMany(pallet => pallet.Elements)
                .HasForeignKey(element => element.PackedPalletId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(element => element.Element)
                .WithMany()
                .HasForeignKey(element => element.ElementId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<UnpackedPlanElement>(entity =>
        {
            entity.HasKey(element => new { element.PackingPlanId, element.ElementId });
            entity.Property(element => element.ElementId).HasMaxLength(450).IsRequired();
            entity.Property(element => element.Mark).HasMaxLength(100);
            entity.Property(element => element.FailureKindCode).HasMaxLength(50).IsRequired();
            entity.HasOne(element => element.PackingPlan)
                .WithMany(plan => plan.UnpackedElements)
                .HasForeignKey(element => element.PackingPlanId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(element => element.Element)
                .WithMany()
                .HasForeignKey(element => element.ElementId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
