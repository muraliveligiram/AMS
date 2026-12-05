using System.Text;
using System.Threading.RateLimiting;
using ApartmentLedger.Application.Common.Interfaces;
using ApartmentLedger.Domain.Common;
using ApartmentLedger.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

namespace ApartmentLedger.Api.Infrastructure;

public static class Policies
{
    public const string AdminOnly = "AdminOnly";

    /// <summary>Admin, or ApartmentAdmin limited to their apartments by <see cref="ApartmentScopeFilter"/> and the services.</summary>
    public const string ManageApartments = "ManageApartments";
    public const string FlatOwnerOnly = "FlatOwnerOnly";
    public const string AuthRateLimit = "auth";
}

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        if (string.IsNullOrWhiteSpace(jwt.SigningKey) || jwt.SigningKey.Length < 32)
            throw new InvalidOperationException(
                "Jwt:SigningKey must be configured (≥ 32 chars). Use `dotnet user-secrets set \"Jwt:SigningKey\" \"...\"` " +
                "or the Jwt__SigningKey environment variable.");

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = TokenService.NameClaim,
                    RoleClaimType = TokenService.RoleClaim
                };
                options.Events = new JwtBearerEvents
                {
                    // Reject tokens of users who were deactivated or whose role changed since the token was issued.
                    OnTokenValidated = async ctx =>
                    {
                        var userId = ctx.Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
                        var role = ctx.Principal?.FindFirst(TokenService.RoleClaim)?.Value;
                        var db = ctx.HttpContext.RequestServices.GetRequiredService<IApplicationDbContext>();
                        var valid = userId is not null && await db.Users.AsNoTracking()
                            .AnyAsync(u => u.Id == userId && u.IsActive && u.Role == role, ctx.HttpContext.RequestAborted);
                        if (!valid) ctx.Fail("User is inactive or their role has changed.");
                    }
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.AdminOnly, p => p.RequireAuthenticatedUser().RequireRole(Roles.Admin))
            .AddPolicy(Policies.ManageApartments, p => p.RequireAuthenticatedUser().RequireRole(Roles.Admin, Roles.ApartmentAdmin))
            .AddPolicy(Policies.FlatOwnerOnly, p => p.RequireAuthenticatedUser().RequireRole(Roles.FlatOwner))
            // Everything requires a valid token unless explicitly marked [AllowAnonymous].
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        return services;
    }

    public static IServiceCollection AddAuthRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(Policies.AuthRateLimit, http => RateLimitPartition.GetFixedWindowLimiter(
                http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        });
        return services;
    }

    public static IServiceCollection AddFrontendCors(this IServiceCollection services, IConfiguration configuration)
    {
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        services.AddCors(options => options.AddDefaultPolicy(policy =>
            policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));
        return services;
    }

    public static IServiceCollection AddSwaggerWithJwt(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(c =>
        {
            c.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Apartment Expense Ledger API",
                Version = "v1",
                Description = "Admin and flat-owner endpoints. Call POST /api/auth/login, then click Authorize and paste the accessToken."
            });
            c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Paste the access token returned by /api/auth/login."
            });
            c.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", document)] = []
            });
            var xml = Path.Combine(AppContext.BaseDirectory, $"{typeof(Program).Assembly.GetName().Name}.xml");
            if (File.Exists(xml)) c.IncludeXmlComments(xml);
            c.SupportNonNullableReferenceTypes();
        });
        return services;
    }
}
