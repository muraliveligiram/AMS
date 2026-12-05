using ApartmentLedger.Application.Common.Security;
using ApartmentLedger.Application.Features.ApartmentExpenses;
using ApartmentLedger.Application.Features.Apartments;
using ApartmentLedger.Application.Features.Categories;
using ApartmentLedger.Application.Features.Dashboard;
using ApartmentLedger.Application.Features.FlatExpenses;
using ApartmentLedger.Application.Features.Flats;
using ApartmentLedger.Application.Features.Ledger;
using ApartmentLedger.Application.Features.Me;
using ApartmentLedger.Application.Features.Owners;
using ApartmentLedger.Application.Features.Payments;
using ApartmentLedger.Application.Features.Water;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace ApartmentLedger.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);

        services.AddScoped<IApartmentAccess, ApartmentAccess>();
        services.AddScoped<IApartmentService, ApartmentService>();
        services.AddScoped<IFlatService, FlatService>();
        services.AddScoped<IFlatOwnerService, FlatOwnerService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IApartmentExpenseService, ApartmentExpenseService>();
        services.AddScoped<IFlatExpenseService, FlatExpenseService>();
        services.AddScoped<ILedgerService, LedgerService>();
        services.AddScoped<IOwnerPortalService, OwnerPortalService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<IWaterService, WaterService>();
        return services;
    }
}
