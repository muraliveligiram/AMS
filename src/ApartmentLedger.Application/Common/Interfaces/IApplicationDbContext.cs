using ApartmentLedger.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ApartmentLedger.Application.Common.Interfaces;

/// <summary>
/// Abstraction over the EF Core context. Each DbSet acts as the repository for its aggregate and
/// <see cref="SaveChangesAsync"/> is the unit of work. Soft-deleted rows are filtered out globally;
/// calling Remove() on a soft-deletable entity marks it deleted instead of removing it.
/// </summary>
public interface IApplicationDbContext
{
    DbSet<ApplicationUser> Users { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<Apartment> Apartments { get; }
    DbSet<Flat> Flats { get; }
    DbSet<FlatOwner> FlatOwners { get; }
    DbSet<ExpenseCategory> ExpenseCategories { get; }
    DbSet<ApartmentExpense> ApartmentExpenses { get; }
    DbSet<FlatExpense> FlatExpenses { get; }
    DbSet<Payment> Payments { get; }
    DbSet<WaterMeterReading> WaterMeterReadings { get; }
    DbSet<WaterTankerPurchase> WaterTankerPurchases { get; }
    DbSet<ApartmentAdminAssignment> ApartmentAdminAssignments { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
