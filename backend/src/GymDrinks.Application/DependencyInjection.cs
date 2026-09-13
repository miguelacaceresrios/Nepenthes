using System.Globalization;
using FluentValidation;
using GymDrinks.Application.Auditing;
using GymDrinks.Application.Common.Auditing;
using GymDrinks.Application.Common.Time;
using GymDrinks.Application.Identity;
using GymDrinks.Application.Inventory.Alerts;
using GymDrinks.Application.Inventory.Catalogs;
using GymDrinks.Application.Inventory.Movements;
using GymDrinks.Application.Inventory.Products;
using GymDrinks.Application.Purchasing.Purchases;
using GymDrinks.Application.Purchasing.Suppliers;
using GymDrinks.Application.Reports;
using GymDrinks.Application.Sales;
using GymDrinks.Application.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace GymDrinks.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ValidatorOptions.Global.LanguageManager.Culture = CultureInfo.GetCultureInfo("es");
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);

        services.AddMemoryCache();
        services.AddSingleton(TimeProvider.System);

        services.AddScoped<IAuditLogger, AuditLogger>();
        services.AddScoped<BusinessCalendar>();
        services.AddScoped<StockAlertEvaluator>();

        services.AddScoped<CategoryService>();
        services.AddScoped<BrandService>();
        services.AddScoped<UnitOfMeasureService>();
        services.AddScoped<ProductService>();
        services.AddScoped<InventoryMovementService>();
        services.AddScoped<StockAlertService>();
        services.AddScoped<SaleService>();
        services.AddScoped<SupplierService>();
        services.AddScoped<PurchaseService>();
        services.AddScoped<AuthService>();
        services.AddScoped<UserService>();
        services.AddScoped<ReportService>();
        services.AddScoped<AuditLogService>();
        services.AddScoped<BusinessSettingsService>();

        return services;
    }
}
