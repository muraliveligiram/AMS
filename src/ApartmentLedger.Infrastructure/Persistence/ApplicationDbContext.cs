using System.Linq.Expressions;
using ApartmentLedger.Application.Common.Interfaces;
using ApartmentLedger.Domain.Common;
using ApartmentLedger.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ApartmentLedger.Infrastructure.Persistence;

public class ApplicationDbContext(
    DbContextOptions<ApplicationDbContext> options,
    ICurrentUserService currentUser,
    IDateTimeProvider clock)
    : IdentityDbContext<ApplicationUser>(options), IApplicationDbContext
{
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Apartment> Apartments => Set<Apartment>();
    public DbSet<Flat> Flats => Set<Flat>();
    public DbSet<FlatOwner> FlatOwners => Set<FlatOwner>();
    public DbSet<ExpenseCategory> ExpenseCategories => Set<ExpenseCategory>();
    public DbSet<ApartmentExpense> ApartmentExpenses => Set<ApartmentExpense>();
    public DbSet<FlatExpense> FlatExpenses => Set<FlatExpense>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<WaterMeterReading> WaterMeterReadings => Set<WaterMeterReading>();
    public DbSet<WaterTankerPurchase> WaterTankerPurchases => Set<WaterTankerPurchase>();
    public DbSet<ApartmentAdminAssignment> ApartmentAdminAssignments => Set<ApartmentAdminAssignment>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Only AspNetUsers, AspNetRoles and AspNetUserRoles are used. Identity's claim, external-login and
        // token tables are dropped: JWTs are issued by TokenService, password-reset tokens are not stored,
        // and there are no external logins or 2FA. Re-add them (remove these lines + new migration) before
        // using UserManager claim/login/authenticator APIs, e.g. for "Sign in with Google" or 2FA.
        builder.Ignore<IdentityUserClaim<string>>();
        builder.Ignore<IdentityRoleClaim<string>>();
        builder.Ignore<IdentityUserLogin<string>>();
        builder.Ignore<IdentityUserToken<string>>();

        builder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);

        // Global soft-delete filter for every ISoftDelete entity.
        foreach (var entityType in builder.Model.GetEntityTypes().Where(t => typeof(ISoftDelete).IsAssignableFrom(t.ClrType)))
        {
            var parameter = Expression.Parameter(entityType.ClrType, "e");
            var body = Expression.Not(Expression.Property(parameter, nameof(ISoftDelete.IsDeleted)));
            builder.Entity(entityType.ClrType).HasQueryFilter(Expression.Lambda(body, parameter));
        }
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        // Dependents (expenses) of soft-deletable principals are always queried by key, and categories
        // that are in use cannot be deleted, so this interaction warning is expected.
        // The unused Identity claim/login/token tables are ignored on purpose (see OnModelCreating).
        optionsBuilder.ConfigureWarnings(w => w.Ignore(
            CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning,
            CoreEventId.MappedEntityTypeIgnoredWarning));
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyAuditAndSoftDelete();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ApplyAuditAndSoftDelete();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void ApplyAuditAndSoftDelete()
    {
        var now = clock.UtcNow;
        var actor = currentUser.Email ?? currentUser.UserId ?? "system";

        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry is { State: EntityState.Deleted, Entity: ISoftDelete softDelete })
            {
                entry.State = EntityState.Modified;
                softDelete.IsDeleted = true;
                softDelete.DeletedAt = now;
                softDelete.DeletedBy = actor;
            }

            if (entry.Entity is not IAuditable auditable) continue;
            switch (entry.State)
            {
                case EntityState.Added:
                    auditable.CreatedAt = now;
                    auditable.CreatedBy ??= actor;
                    break;
                case EntityState.Modified:
                    auditable.UpdatedAt = now;
                    auditable.UpdatedBy = actor;
                    entry.Property(nameof(IAuditable.CreatedAt)).IsModified = false;
                    entry.Property(nameof(IAuditable.CreatedBy)).IsModified = false;
                    break;
            }
        }
    }
}
