using ApartmentLedger.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApartmentLedger.Infrastructure.Persistence.Configurations;

internal sealed class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> b)
    {
        b.Property(u => u.FullName).HasMaxLength(150).IsRequired();
        b.Property(u => u.Role).HasMaxLength(20).IsRequired();
        b.Property(u => u.CreatedBy).HasMaxLength(256);
        b.Property(u => u.UpdatedBy).HasMaxLength(256);
        b.HasIndex(u => u.Role);
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> b)
    {
        b.HasKey(t => t.Id);
        b.Property(t => t.TokenHash).HasMaxLength(128).IsRequired();
        b.Property(t => t.ReplacedByTokenHash).HasMaxLength(128);
        b.Property(t => t.CreatedByIp).HasMaxLength(64);
        b.HasIndex(t => t.TokenHash).IsUnique();
        b.HasOne(t => t.User).WithMany(u => u.RefreshTokens).HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ApartmentConfiguration : IEntityTypeConfiguration<Apartment>
{
    public void Configure(EntityTypeBuilder<Apartment> b)
    {
        b.ConfigureBase();
        b.Property(a => a.Name).HasMaxLength(150).IsRequired();
        b.Property(a => a.Address).HasMaxLength(300).IsRequired();
        b.Property(a => a.City).HasMaxLength(100).IsRequired();
        b.Property(a => a.SplitMethod).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(a => a.Name).IsUnique().HasFilter("[IsDeleted] = 0");
        b.ToTable(t => t.HasCheckConstraint("CK_Apartments_TotalFlats", "[TotalFlats] > 0"));
    }
}

internal sealed class FlatConfiguration : IEntityTypeConfiguration<Flat>
{
    public void Configure(EntityTypeBuilder<Flat> b)
    {
        b.ConfigureBase();
        b.Property(f => f.FlatNumber).HasMaxLength(20).IsRequired();
        b.Property(f => f.AreaSqFt).HasPrecision(10, 2);
        b.HasIndex(f => new { f.ApartmentId, f.FlatNumber }).IsUnique().HasFilter("[IsDeleted] = 0");
        b.HasOne(f => f.Apartment).WithMany(a => a.Flats).HasForeignKey(f => f.ApartmentId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("CK_Flats_AreaSqFt", "[AreaSqFt] > 0"));
    }
}

internal sealed class ApartmentAdminAssignmentConfiguration : IEntityTypeConfiguration<ApartmentAdminAssignment>
{
    public void Configure(EntityTypeBuilder<ApartmentAdminAssignment> b)
    {
        b.HasKey(a => new { a.ApartmentId, a.UserId });
        b.Property(a => a.CreatedBy).HasMaxLength(256);
        b.HasOne(a => a.Apartment).WithMany(x => x.Admins).HasForeignKey(a => a.ApartmentId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(a => a.User).WithMany(u => u.ManagedApartments).HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(a => a.UserId);
    }
}

internal sealed class FlatOwnerConfiguration : IEntityTypeConfiguration<FlatOwner>
{
    public void Configure(EntityTypeBuilder<FlatOwner> b)
    {
        b.ConfigureBase();
        b.Property(o => o.OwnerName).HasMaxLength(150).IsRequired();
        b.Property(o => o.Phone).HasMaxLength(20);
        b.Property(o => o.Email).HasMaxLength(256);
        b.Ignore(o => o.IsCurrent);
        b.HasOne(o => o.Flat).WithMany(f => f.Owners).HasForeignKey(o => o.FlatId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(o => o.User).WithMany(u => u.Ownerships).HasForeignKey(o => o.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(o => o.UserId);
        // At most one current (open-ended) owner per flat.
        b.HasIndex(o => o.FlatId).IsUnique().HasFilter("[OwnershipEndDate] IS NULL AND [IsDeleted] = 0")
            .HasDatabaseName("UX_FlatOwners_CurrentOwner");
        b.ToTable(t => t.HasCheckConstraint("CK_FlatOwners_Dates", "[OwnershipEndDate] IS NULL OR [OwnershipEndDate] >= [OwnershipStartDate]"));
    }
}

internal sealed class ExpenseCategoryConfiguration : IEntityTypeConfiguration<ExpenseCategory>
{
    public void Configure(EntityTypeBuilder<ExpenseCategory> b)
    {
        b.ConfigureBase();
        b.Property(c => c.Name).HasMaxLength(100).IsRequired();
        b.HasIndex(c => c.Name).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

internal sealed class ApartmentExpenseConfiguration : IEntityTypeConfiguration<ApartmentExpense>
{
    public void Configure(EntityTypeBuilder<ApartmentExpense> b)
    {
        b.ConfigureBase();
        b.Property(e => e.Amount).HasPrecision(18, 2);
        b.Property(e => e.Description).HasMaxLength(500);
        b.Property(e => e.BillReference).HasMaxLength(100);
        b.HasOne(e => e.Apartment).WithMany(a => a.Expenses).HasForeignKey(e => e.ApartmentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(e => e.Category).WithMany().HasForeignKey(e => e.CategoryId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(e => new { e.ApartmentId, e.Year, e.Month });
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_ApartmentExpenses_Amount", "[Amount] > 0");
            t.HasCheckConstraint("CK_ApartmentExpenses_Month", "[Month] BETWEEN 1 AND 12");
        });
    }
}

internal sealed class FlatExpenseConfiguration : IEntityTypeConfiguration<FlatExpense>
{
    public void Configure(EntityTypeBuilder<FlatExpense> b)
    {
        b.ConfigureBase();
        b.Property(e => e.Amount).HasPrecision(18, 2);
        b.Property(e => e.Description).HasMaxLength(500);
        b.HasOne(e => e.Flat).WithMany(f => f.Expenses).HasForeignKey(e => e.FlatId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(e => e.Category).WithMany().HasForeignKey(e => e.CategoryId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(e => new { e.FlatId, e.Year, e.Month });
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_FlatExpenses_Amount", "[Amount] > 0");
            t.HasCheckConstraint("CK_FlatExpenses_Month", "[Month] BETWEEN 1 AND 12");
        });
    }
}

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> b)
    {
        b.ConfigureBase();
        b.Property(p => p.Amount).HasPrecision(18, 2);
        b.Property(p => p.Mode).HasConversion<string>().HasMaxLength(20);
        b.Property(p => p.Reference).HasMaxLength(100);
        b.Property(p => p.Notes).HasMaxLength(500);
        b.HasOne(p => p.Flat).WithMany(f => f.Payments).HasForeignKey(p => p.FlatId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(p => new { p.FlatId, p.Year, p.Month });
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Payments_Amount", "[Amount] > 0");
            t.HasCheckConstraint("CK_Payments_Month", "[Month] BETWEEN 1 AND 12");
        });
    }
}

internal sealed class WaterMeterReadingConfiguration : IEntityTypeConfiguration<WaterMeterReading>
{
    public void Configure(EntityTypeBuilder<WaterMeterReading> b)
    {
        b.ConfigureBase();
        b.Property(r => r.OpeningReading).HasPrecision(14, 2);
        b.Property(r => r.ClosingReading).HasPrecision(14, 2);
        b.Ignore(r => r.Consumption);
        b.HasOne(r => r.Flat).WithMany(f => f.WaterReadings).HasForeignKey(r => r.FlatId).OnDelete(DeleteBehavior.Restrict);
        // One reading row per flat per month.
        b.HasIndex(r => new { r.FlatId, r.Year, r.Month }).IsUnique().HasFilter("[IsDeleted] = 0");
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_WaterMeterReadings_Month", "[Month] BETWEEN 1 AND 12");
            t.HasCheckConstraint("CK_WaterMeterReadings_Opening", "[OpeningReading] >= 0");
            t.HasCheckConstraint("CK_WaterMeterReadings_Closing", "[ClosingReading] IS NULL OR [ClosingReading] >= [OpeningReading]");
        });
    }
}

internal sealed class WaterTankerPurchaseConfiguration : IEntityTypeConfiguration<WaterTankerPurchase>
{
    public void Configure(EntityTypeBuilder<WaterTankerPurchase> b)
    {
        b.ConfigureBase();
        b.Property(t => t.PricePerTanker).HasPrecision(18, 2);
        b.Property(t => t.Description).HasMaxLength(200);
        b.Ignore(t => t.Amount);
        b.HasOne(t => t.Apartment).WithMany().HasForeignKey(t => t.ApartmentId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(t => new { t.ApartmentId, t.Year, t.Month });
        b.ToTable(t =>
        {
            t.HasCheckConstraint("CK_WaterTankerPurchases_Count", "[TankerCount] > 0");
            t.HasCheckConstraint("CK_WaterTankerPurchases_Price", "[PricePerTanker] > 0");
            t.HasCheckConstraint("CK_WaterTankerPurchases_Month", "[Month] BETWEEN 1 AND 12");
        });
    }
}
