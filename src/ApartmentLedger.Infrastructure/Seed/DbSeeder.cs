using ApartmentLedger.Application.Common.Interfaces;
using ApartmentLedger.Domain.Common;
using ApartmentLedger.Domain.Entities;
using ApartmentLedger.Domain.Enums;
using ApartmentLedger.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ApartmentLedger.Infrastructure.Seed;

/// <summary>Idempotent seeding of roles, the admin account, default categories and optional sample data.</summary>
public sealed class DbSeeder(
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    IDateTimeProvider clock,
    IOptions<DatabaseOptions> options,
    ILogger<DbSeeder> logger)
{
    private readonly DatabaseOptions _options = options.Value;

    public async Task RunAsync(CancellationToken ct = default)
    {
        if (_options.ApplyMigrationsOnStartup && db.Database.IsRelational())
        {
            logger.LogInformation("Applying database migrations…");
            await db.Database.MigrateAsync(ct);
        }

        if (!_options.Seed) return;

        await SeedRolesAsync();
        await SeedAdminAsync();
        await SeedCategoriesAsync(ct);
        if (_options.SeedSampleData)
            await SeedSampleDataAsync(ct);
    }

    private async Task SeedRolesAsync()
    {
        foreach (var role in Roles.All)
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
    }

    private async Task SeedAdminAsync()
    {
        if (await userManager.FindByEmailAsync(_options.AdminEmail) is not null) return;
        if (string.IsNullOrWhiteSpace(_options.AdminPassword))
        {
            logger.LogWarning("Database:AdminPassword is not configured – skipping admin seed.");
            return;
        }

        await CreateUserAsync("System Administrator", _options.AdminEmail, null, Roles.Admin, _options.AdminPassword);
        logger.LogInformation("Seeded admin user {Email}", _options.AdminEmail);
    }

    private async Task SeedCategoriesAsync(CancellationToken ct)
    {
        var existing = await db.ExpenseCategories.IgnoreQueryFilters().Select(c => c.Name).ToListAsync(ct);
        var missing = ExpenseCategory.Defaults.Except(existing, StringComparer.OrdinalIgnoreCase).ToList();
        if (missing.Count == 0) return;
        db.ExpenseCategories.AddRange(missing.Select(n => new ExpenseCategory { Name = n, IsActive = true }));
        await db.SaveChangesAsync(ct);
    }

    private async Task SeedSampleDataAsync(CancellationToken ct)
    {
        if (await db.Apartments.IgnoreQueryFilters().AnyAsync(ct)) return;
        if (string.IsNullOrWhiteSpace(_options.SampleOwnerPassword))
        {
            logger.LogWarning("Database:SampleOwnerPassword is not configured – skipping sample data.");
            return;
        }

        var apartment = new Apartment
        {
            Name = "Green Meadows Residency",
            Address = "12, 4th Cross, HAL 2nd Stage, Indiranagar",
            City = "Bengaluru",
            TotalFlats = 6,
            SplitMethod = SplitMethod.Equal
        };
        var flats = new[]
        {
            new Flat { FlatNumber = "101", Floor = 1, AreaSqFt = 1150, IsOccupied = true },
            new Flat { FlatNumber = "102", Floor = 1, AreaSqFt = 980, IsOccupied = true },
            new Flat { FlatNumber = "201", Floor = 2, AreaSqFt = 1150, IsOccupied = true },
            new Flat { FlatNumber = "202", Floor = 2, AreaSqFt = 980, IsOccupied = false },
            new Flat { FlatNumber = "301", Floor = 3, AreaSqFt = 1320, IsOccupied = true },
            new Flat { FlatNumber = "302", Floor = 3, AreaSqFt = 1050, IsOccupied = true }
        };
        foreach (var f in flats) apartment.Flats.Add(f);
        db.Apartments.Add(apartment);
        await db.SaveChangesAsync(ct);

        var pwd = _options.SampleOwnerPassword;
        var ravi = await CreateUserAsync("Ravi Kumar", "ravi@ledger.local", "98450 11111", Roles.FlatOwner, pwd);
        var priya = await CreateUserAsync("Priya Sharma", "priya@ledger.local", "98450 22222", Roles.FlatOwner, pwd);
        var arjun = await CreateUserAsync("Arjun Mehta", "arjun@ledger.local", "98450 33333", Roles.FlatOwner, pwd);
        var suresh = await CreateUserAsync("Suresh Nair", "suresh@ledger.local", "98450 44444", Roles.FlatOwner, pwd);
        var lakshmi = await CreateUserAsync("Lakshmi Iyer", "lakshmi@ledger.local", "98450 55555", Roles.FlatOwner, pwd);
        var faiz = await CreateUserAsync("Mohammed Faiz", "faiz@ledger.local", "98450 66666", Roles.FlatOwner, pwd);
        var meera = await CreateUserAsync("Meera Rao", "meera@ledger.local", "98450 77777", Roles.ApartmentAdmin, pwd);
        db.ApartmentAdminAssignments.Add(new ApartmentAdminAssignment { ApartmentId = apartment.Id, UserId = meera.Id, CreatedAt = clock.UtcNow, CreatedBy = "system" });

        FlatOwner Own(Flat flat, ApplicationUser u, DateOnly start, DateOnly? end = null) => new()
        {
            FlatId = flat.Id, UserId = u.Id, OwnerName = u.FullName, Phone = u.PhoneNumber, Email = u.Email,
            OwnershipStartDate = start, OwnershipEndDate = end
        };

        db.FlatOwners.AddRange(
            Own(flats[0], ravi, new DateOnly(2021, 6, 1)),
            Own(flats[3], ravi, new DateOnly(2023, 1, 15)),          // Ravi owns two flats (101, 202)
            Own(flats[1], priya, new DateOnly(2020, 4, 1)),
            Own(flats[2], arjun, new DateOnly(2022, 9, 1)),
            Own(flats[4], suresh, new DateOnly(2019, 1, 1), new DateOnly(2024, 3, 31)), // ownership history for 301
            Own(flats[4], lakshmi, new DateOnly(2024, 4, 1)),
            Own(flats[5], faiz, new DateOnly(2021, 11, 1)));
        await db.SaveChangesAsync(ct);

        var categories = await db.ExpenseCategories.ToDictionaryAsync(c => c.Name, c => c.Id, ct);
        var prev = clock.Today.AddMonths(-1);
        var prev2 = clock.Today.AddMonths(-2);

        // Month 1 (two months ago): ₹78,750.00 → ₹13,125.00 per flat (divides evenly).
        AddCommon(apartment.Id, categories, prev2, [
            ("Electricity", 18_450m, "Common area & pump electricity", "BESCOM-" + prev2.ToString("yyyyMM")),
            ("Water", 9_800m, "Tanker water – 4 loads", "TNK-" + prev2.ToString("yyMM") + "-04"),
            ("Security", 24_000m, "Security agency – 2 guards", "SEC-" + prev2.ToString("yyyyMM")),
            ("Housekeeping", 12_000m, "Housekeeping staff salary", null),
            ("Lift Maintenance", 4_500m, "Monthly AMC", "OTIS-AMC-" + prev2.ToString("yyyyMM")),
            ("Repairs", 4_000m, "Terrace drain repair", null),
            ("Sinking Fund", 6_000m, "Monthly sinking fund contribution", null)]);

        // Month 2 (previous month): ₹81,234.50 → shares need a rounding adjustment on the last flat.
        AddCommon(apartment.Id, categories, prev, [
            ("Electricity", 19_872.50m, "Common area & pump electricity", "BESCOM-" + prev.ToString("yyyyMM")),
            ("Water", 11_200m, "Tanker water – 5 loads", "TNK-" + prev.ToString("yyMM") + "-05"),
            ("Security", 24_000m, "Security agency – 2 guards", "SEC-" + prev.ToString("yyyyMM")),
            ("Housekeeping", 12_000m, "Housekeeping staff salary", null),
            ("Lift Maintenance", 4_500m, "Monthly AMC", "OTIS-AMC-" + prev.ToString("yyyyMM")),
            ("Repairs", 2_662m, "Gate motor servicing", "INV-2291"),
            ("Sinking Fund", 6_000m, "Monthly sinking fund contribution", null),
            ("Misc", 1_000m, "Festival decorations", null)]);

        void AddFlatCharge(Flat flat, DateOnly month, string category, decimal amount, string description) =>
            db.FlatExpenses.Add(new FlatExpense
            {
                FlatId = flat.Id, CategoryId = categories[category], Month = month.Month, Year = month.Year,
                Amount = amount, Description = description
            });

        AddFlatCharge(flats[0], prev2, "Misc", 500m, "Second covered parking slot");
        AddFlatCharge(flats[0], prev, "Misc", 500m, "Second covered parking slot");
        AddFlatCharge(flats[2], prev, "Repairs", 1_850m, "Bathroom leak repair (inside flat)");
        AddFlatCharge(flats[5], prev, "Misc", 250m, "Late payment penalty");

        // Payments. Month 1: everyone paid; 101 rounded up (₹375 extra → spare fund).
        // Month 2: a mix of paid, partial, unpaid and an overpayment from 301.
        void Pay(Flat flat, DateOnly month, decimal amount, int day, PaymentMode mode, string? reference = null) =>
            db.Payments.Add(new Payment
            {
                FlatId = flat.Id, Month = month.Month, Year = month.Year, Amount = amount, Mode = mode, Reference = reference,
                // Paid early in the following month (never later than today).
                PaidOn = new[] { new DateOnly(month.Year, month.Month, 1).AddMonths(1).AddDays(day - 1), clock.Today }.Min()
            });

        Pay(flats[0], prev2, 14_000m, 3, PaymentMode.Upi, "UPI-55120");
        Pay(flats[1], prev2, 13_125m, 5, PaymentMode.BankTransfer, "NEFT-88231");
        Pay(flats[2], prev2, 13_125m, 6, PaymentMode.Upi);
        Pay(flats[3], prev2, 13_125m, 6, PaymentMode.Upi);
        Pay(flats[4], prev2, 13_125m, 8, PaymentMode.Cheque, "CHQ-004512");
        Pay(flats[5], prev2, 13_125m, 9, PaymentMode.Cash);

        Pay(flats[0], prev, 14_039.08m, 2, PaymentMode.Upi, "UPI-61877");
        Pay(flats[1], prev, 10_000m, 4, PaymentMode.Cash);
        Pay(flats[2], prev, 15_389.08m, 5, PaymentMode.BankTransfer, "IMPS-30018");
        Pay(flats[4], prev, 14_000m, 5, PaymentMode.Upi, "UPI-61990");

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Seeded sample apartment '{Apartment}' with {Flats} flats", apartment.Name, flats.Length);
    }

    private void AddCommon(int apartmentId, IReadOnlyDictionary<string, int> categories, DateOnly month,
        IEnumerable<(string Category, decimal Amount, string Description, string? Bill)> lines)
    {
        var day = 5;
        foreach (var (category, amount, description, bill) in lines)
        {
            db.ApartmentExpenses.Add(new ApartmentExpense
            {
                ApartmentId = apartmentId, CategoryId = categories[category], Month = month.Month, Year = month.Year,
                Amount = amount, ExpenseDate = new DateOnly(month.Year, month.Month, Math.Min(day, 28)),
                Description = description, BillReference = bill
            });
            day += 3;
        }
    }

    private async Task<ApplicationUser> CreateUserAsync(string name, string email, string? phone, string role, string password)
    {
        var existing = await userManager.FindByEmailAsync(email);
        if (existing is not null) return existing;

        var user = new ApplicationUser
        {
            UserName = email, Email = email, EmailConfirmed = true, FullName = name, PhoneNumber = phone, Role = role, IsActive = true
        };
        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
            throw new InvalidOperationException($"Seeding user {email} failed: {string.Join("; ", result.Errors.Select(e => e.Description))}");
        await userManager.AddToRoleAsync(user, role);
        return user;
    }
}
