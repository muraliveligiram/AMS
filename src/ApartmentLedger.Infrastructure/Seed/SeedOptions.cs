namespace ApartmentLedger.Infrastructure.Seed;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>Apply pending EF Core migrations when the API starts.</summary>
    public bool ApplyMigrationsOnStartup { get; set; }

    /// <summary>Seed roles, the admin user and default categories (idempotent).</summary>
    public bool Seed { get; set; }

    /// <summary>Also seed the sample apartment, flats, owners and two months of expenses (only if no apartment exists).</summary>
    public bool SeedSampleData { get; set; }

    public string AdminEmail { get; set; } = "admin@ledger.local";
    public string AdminPassword { get; set; } = "Admin@123";
    public string SampleOwnerPassword { get; set; } = string.Empty;
}
