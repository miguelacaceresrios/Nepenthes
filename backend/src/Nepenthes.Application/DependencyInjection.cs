using System.Globalization;
using FluentValidation;
using Nepenthes.Application.Auditing;
using Nepenthes.Application.Common.Auditing;
using Nepenthes.Application.Common.Time;
using Nepenthes.Application.Identity;
using Nepenthes.Application.Inventory.Alerts;
using Nepenthes.Application.Inventory.Catalogs;
using Nepenthes.Application.Inventory.Movements;
using Nepenthes.Application.Inventory.Products;
using Nepenthes.Application.Purchasing.Purchases;
using Nepenthes.Application.Purchasing.Suppliers;
using Nepenthes.Application.Reports;
using Nepenthes.Application.Sales;
using Nepenthes.Application.Sales.CashShifts;
using Nepenthes.Application.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace Nepenthes.Application;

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
        services.AddScoped<CashShiftService>();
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
