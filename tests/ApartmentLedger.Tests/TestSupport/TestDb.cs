using ApartmentLedger.Application.Common.Interfaces;
using ApartmentLedger.Domain.Common;
using ApartmentLedger.Domain.Entities;
using ApartmentLedger.Domain.Enums;
using ApartmentLedger.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApartmentLedger.Tests.TestSupport;

public sealed class FakeClock(DateOnly today) : IDateTimeProvider
{
    public DateOnly TodayValue { get; set; } = today;
    public DateTime UtcNow => TodayValue.ToDateTime(new TimeOnly(6, 0), DateTimeKind.Utc);
    public DateOnly Today => TodayValue;
}

public sealed class FakeCurrentUser(string? userId = "admin-id", string? email = "admin@test.local", params string[] roles) : ICurrentUserService
{
    public string? UserId => userId;
    public string? Email => email;
    public bool IsAuthenticated => userId is not null;
    public bool IsInRole(string role) => roles.Contains(role);
}

/// <summary>Creates an isolated EF Core in-memory database per test (query filters + audit logic included).</summary>
public static class TestDb
{
    public static ApplicationDbContext Create(IDateTimeProvider? clock = null, ICurrentUserService? user = null)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"ledger-tests-{Guid.NewGuid()}")
            .Options;
        return new ApplicationDbContext(options, user ?? new FakeCurrentUser(roles: Roles.Admin), clock ?? new FakeClock(new DateOnly(2026, 11, 15)));
    }
}

/// <summary>Small fluent builder for ledger scenarios.</summary>
public sealed class Scenario(ApplicationDbContext db)
{
    public ApplicationDbContext Db { get; } = db;
    public Apartment Apartment { get; private set; } = null!;
    public List<Flat> Flats { get; } = [];
    public Dictionary<string, ExpenseCategory> Categories { get; } = [];

    public static Scenario Create(ApplicationDbContext db, SplitMethod split, params (string Number, int Floor, decimal Area)[] flats)
    {
        var s = new Scenario(db);
        foreach (var name in ExpenseCategory.Defaults)
        {
            var c = new ExpenseCategory { Name = name, IsActive = true };
            db.ExpenseCategories.Add(c);
            s.Categories[name] = c;
        }

        s.Apartment = new Apartment { Name = "Test Towers", Address = "1 Main Rd", City = "Pune", TotalFlats = flats.Length, SplitMethod = split };
        db.Apartments.Add(s.Apartment);
        foreach (var (number, floor, area) in flats)
        {
            var f = new Flat { Apartment = s.Apartment, FlatNumber = number, Floor = floor, AreaSqFt = area, IsOccupied = true };
            db.Flats.Add(f);
            s.Flats.Add(f);
        }
        db.SaveChanges();
        return s;
    }

    public Scenario Common(string category, decimal amount, int month, int year)
    {
        Db.ApartmentExpenses.Add(new ApartmentExpense
        {
            ApartmentId = Apartment.Id, CategoryId = Categories[category].Id, Month = month, Year = year,
            Amount = amount, ExpenseDate = new DateOnly(year, month, 1)
        });
        Db.SaveChanges();
        return this;
    }

    public Scenario FlatCharge(int flatIndex, string category, decimal amount, int month, int year, string? description = null)
    {
        Db.FlatExpenses.Add(new FlatExpense
        {
            FlatId = Flats[flatIndex].Id, CategoryId = Categories[category].Id, Month = month, Year = year,
            Amount = amount, Description = description
        });
        Db.SaveChanges();
        return this;
    }

    public Scenario Tankers(int count, decimal pricePerTanker, int month, int year)
    {
        Db.WaterTankerPurchases.Add(new WaterTankerPurchase
        {
            ApartmentId = Apartment.Id, TankerCount = count, PricePerTanker = pricePerTanker, Month = month, Year = year
        });
        Db.SaveChanges();
        return this;
    }

    public Scenario Meter(int flatIndex, decimal opening, decimal? closing, int month, int year)
    {
        Db.WaterMeterReadings.Add(new WaterMeterReading
        {
            FlatId = Flats[flatIndex].Id, OpeningReading = opening, ClosingReading = closing, Month = month, Year = year
        });
        Db.SaveChanges();
        return this;
    }

    public ApplicationUser User(string id, string name, string role = Roles.FlatOwner)
    {
        var user = Db.Users.Find(id);
        if (user is not null) return user;
        user = new ApplicationUser { Id = id, UserName = id + "@test.local", Email = id + "@test.local", FullName = name, Role = role, IsActive = true };
        Db.Users.Add(user);
        Db.SaveChanges();
        return user;
    }

    public Scenario Owner(int flatIndex, string userId, string name, DateOnly start, DateOnly? end = null)
    {
        User(userId, name);
        Db.FlatOwners.Add(new FlatOwner
        {
            FlatId = Flats[flatIndex].Id, UserId = userId, OwnerName = name, OwnershipStartDate = start, OwnershipEndDate = end
        });
        Db.SaveChanges();
        return this;
    }
}
