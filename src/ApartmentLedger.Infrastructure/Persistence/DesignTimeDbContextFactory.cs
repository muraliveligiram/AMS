using ApartmentLedger.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ApartmentLedger.Infrastructure.Persistence;

/// <summary>
/// Used only by `dotnet ef` (migrations add / script). Reads the connection string from the
/// ConnectionStrings__DefaultConnection environment variable, falling back to a placeholder that is
/// sufficient for generating migrations (no database connection is made).
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
                               ?? "Server=localhost;Database=ApartmentLedger;Trusted_Connection=True;TrustServerCertificate=True";
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(connectionString, sql => sql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName))
            .Options;
        return new ApplicationDbContext(options, new DesignTimeUser(), new DesignTimeClock());
    }

    private sealed class DesignTimeUser : ICurrentUserService
    {
        public string? UserId => null;
        public string? Email => null;
        public bool IsAuthenticated => false;
        public bool IsInRole(string role) => false;
    }

    private sealed class DesignTimeClock : IDateTimeProvider
    {
        public DateTime UtcNow => DateTime.UtcNow;
        public DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);
    }
}
