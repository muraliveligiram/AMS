using ApartmentLedger.Application.Common.Interfaces;
using ApartmentLedger.Application.Features.Auth;
using ApartmentLedger.Application.Features.Ledger;
using ApartmentLedger.Application.Features.Payments;
using ApartmentLedger.Application.Features.Users;
using ApartmentLedger.Domain.Entities;
using ApartmentLedger.Infrastructure.Identity;
using ApartmentLedger.Infrastructure.Persistence;
using ApartmentLedger.Infrastructure.Reports;
using ApartmentLedger.Infrastructure.Seed;
using ApartmentLedger.Infrastructure.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ApartmentLedger.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection is not configured. Set it with " +
                "`dotnet user-secrets set \"ConnectionStrings:DefaultConnection\" \"...\"` or the " +
                "ConnectionStrings__DefaultConnection environment variable.");

        services.AddOptions<AppOptions>().Bind(configuration.GetSection(AppOptions.SectionName));
        services.AddOptions<DatabaseOptions>().Bind(configuration.GetSection(DatabaseOptions.SectionName));
        services.AddOptions<JwtOptions>().Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations().ValidateOnStart();

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();

        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseSqlServer(connectionString, sql =>
            {
                sql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.FullName);
                sql.EnableRetryOnFailure(3);
            }));
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());

        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireNonAlphanumeric = true;
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();

        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddSingleton<IStatementPdfRenderer, StatementPdfRenderer>();
        services.AddSingleton<IPaymentsPdfRenderer, PaymentsPdfRenderer>();
        services.AddSingleton<ILedgerPdfRenderer, LedgerPdfRenderer>();
        services.AddScoped<DbSeeder>();
        return services;
    }
}
