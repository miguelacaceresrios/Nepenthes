using GymDrinks.Application.Common.Abstractions;
using GymDrinks.Application.Common.Auditing;
using GymDrinks.Application.Common.Contracts;
using GymDrinks.Application.Common.Exceptions;
using GymDrinks.Application.Common.Formatting;
using GymDrinks.Application.Common.Options;
using GymDrinks.Application.Common.Paging;
using GymDrinks.Application.Common.Persistence;
using GymDrinks.Application.Common.Time;
using GymDrinks.Application.Inventory.Alerts;
using GymDrinks.Application.Sales.Tickets;
using GymDrinks.Domain.Auditing;
using GymDrinks.Domain.Identity;
using GymDrinks.Domain.Sales;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GymDrinks.Application.Sales;

public sealed class SaleService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IAuditLogger auditLogger,
    StockAlertEvaluator stockAlertEvaluator,
    BusinessCalendar calendar,
    ITicketPdfGenerator ticketPdfGenerator,
    IOptions<SalesOptions> salesOptions,
    TimeProvider timeProvider)
{
    private TimeSpan CashierVoidWindow => TimeSpan.FromMinutes(salesOptions.Value.CashierVoidWindowMinutes);

    public async Task<SaleDetailDto> RegisterAsync(RegisterSaleRequest request, CancellationToken cancellationToken)
    {
        var saleId = await ConcurrencyRetry.ExecuteAsync(db, async () =>
        {
            var cashierId = currentUser.RequireUserId();

            if (request.ReplacesSaleId is { } replacedSaleId)
            {
                await EnsureCanBeReplacedAsync(replacedSaleId, cashierId, cancellationToken);
            }

            var productIds = request.Items.Select(item => item.ProductId).Distinct().ToList();
            var products = await db.Products
                .Where(product => productIds.Contains(product.Id))
                .ToDictionaryAsync(product => product.Id, cancellationToken);

            var missingProductId = productIds.FirstOrDefault(id => !products.ContainsKey(id));
            if (missingProductId != 0)
            {
                throw new NotFoundException("Producto", missingProductId);
            }

            var sale = Sale.Create(
                cashierId,
                timeProvider.GetUtcDateTime(),
                request.Items.Select(item => new SaleLine(products[item.ProductId], item.Quantity)),
                request.PaymentMethod,
                request.AmountReceived,
                request.ReplacesSaleId);

            db.Sales.Add(sale);
            await stockAlertEvaluator.EvaluateAsync(products.Values, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);

            return sale.Id;
        });

        return await GetAsync(saleId, cancellationToken);
    }

    public async Task<SaleDetailDto> VoidAsync(int id, VoidSaleRequest request, CancellationToken cancellationToken)
    {
        await ConcurrencyRetry.ExecuteAsync(db, async () =>
        {
            var sale = await db.Sales
                .Include(item => item.Items)
                .ThenInclude(item => item.Product)
                .FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
                ?? throw new NotFoundException("Venta", id);

            var userId = currentUser.RequireUserId();
            var now = timeProvider.GetUtcDateTime();

            if (sale.Status == SaleStatus.Completed
                && !SaleVoidPolicy.CanVoid(sale, userId, currentUser.Role ?? UserRole.Cashier, now, CashierVoidWindow))
            {
                throw new ForbiddenException(
                    "sale.void_not_allowed",
                    $"Solo puedes anular tus propias ventas durante los {salesOptions.Value.CashierVoidWindowMinutes} minutos siguientes. Pide ayuda a un administrador.");
            }

            sale.Void(userId, request.Reason, now);

            auditLogger.Record(
                AuditAction.SaleVoided,
                nameof(Sale),
                sale.Id,
                new { Number = sale.Number, sale.Total, sale.PaymentMethod, Status = SaleStatus.Completed },
                new { sale.Status },
                request.Reason);

            await stockAlertEvaluator.EvaluateAsync(sale.Items.Select(item => item.Product), cancellationToken);
            await db.SaveChangesAsync(cancellationToken);

            return sale.Id;
        });

        return await GetAsync(id, cancellationToken);
    }

    public async Task<SaleDetailDto> GetAsync(int id, CancellationToken cancellationToken)
    {
        var sale = await db.Sales
            .AsNoTracking()
            .Where(item => item.Id == id)
            .Select(item => new
            {
                item.Id,
                item.SoldAt,
                item.CashierId,
                CashierName = item.Cashier.FullName,
                item.PaymentMethod,
                item.Total,
                item.AmountReceived,
                item.ChangeGiven,
                item.Status,
                item.VoidedAt,
                VoidedByName = item.VoidedBy != null ? item.VoidedBy.FullName : null,
                item.VoidReason,
                item.ReplacesSaleId,
                ReplacedBySaleId = db.Sales
                    .Where(replacement => replacement.ReplacesSaleId == item.Id)
                    .Select(replacement => (int?)replacement.Id)
                    .FirstOrDefault(),
                Items = item.Items
                    .OrderBy(line => line.Id)
                    .Select(line => new SaleItemDto(line.ProductId, line.ProductName, line.Quantity, line.UnitPrice, line.LineTotal))
                    .ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Venta", id);

        var userId = currentUser.RequireUserId();
        if (!currentUser.IsAdmin() && sale.CashierId != userId)
        {
            throw new ForbiddenException("sale.view_not_allowed", "Solo puedes consultar tus propias ventas.");
        }

        return new SaleDetailDto(
            sale.Id,
            Sale.FormatNumber(sale.Id),
            sale.SoldAt,
            sale.CashierId,
            sale.CashierName,
            sale.PaymentMethod,
            sale.Total,
            sale.AmountReceived,
            sale.ChangeGiven,
            sale.Status,
            sale.VoidedAt,
            sale.VoidedByName,
            sale.VoidReason,
            sale.ReplacesSaleId,
            sale.ReplacesSaleId is { } replacesId ? Sale.FormatNumber(replacesId) : null,
            sale.ReplacedBySaleId,
            sale.ReplacedBySaleId is { } replacedById ? Sale.FormatNumber(replacedById) : null,
            sale.Items,
            CanCurrentUserVoid(sale.Status, sale.CashierId, sale.SoldAt));
    }

    public async Task<SaleSearchResult> SearchAsync(SaleSearchQuery query, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();
        var isAdmin = currentUser.IsAdmin();
        var timeZone = await calendar.GetTimeZoneAsync(cancellationToken);

        var sales = db.Sales.AsNoTracking();
        var from = query.From;

        if (isAdmin)
        {
            if (query.CashierId is { } cashierId)
            {
                sales = sales.Where(sale => sale.CashierId == cashierId);
            }
        }
        else
        {
            sales = sales.Where(sale => sale.CashierId == userId);
            from ??= await calendar.GetTodayAsync(cancellationToken);
        }

        if (from is { } fromDate)
        {
            var fromUtc = BusinessCalendar.StartOfDayUtc(fromDate, timeZone);
            sales = sales.Where(sale => sale.SoldAt >= fromUtc);
        }

        if (query.To is { } toDate)
        {
            var toUtc = BusinessCalendar.StartOfDayUtc(toDate.AddDays(1), timeZone);
            sales = sales.Where(sale => sale.SoldAt < toUtc);
        }

        if (query.PaymentMethod is { } paymentMethod)
        {
            sales = sales.Where(sale => sale.PaymentMethod == paymentMethod);
        }

        var totals = new SaleTotalsDto(
            await sales.CountAsync(sale => sale.Status == SaleStatus.Completed, cancellationToken),
            await sales.Where(sale => sale.Status == SaleStatus.Completed).SumAsync(sale => (decimal?)sale.Total, cancellationToken) ?? 0,
            await sales.CountAsync(sale => sale.Status == SaleStatus.Voided, cancellationToken));

        if (query.Status is { } status)
        {
            sales = sales.Where(sale => sale.Status == status);
        }

        var voidWindowStart = timeProvider.GetUtcDateTime() - CashierVoidWindow;

        var page = await sales
            .OrderByDescending(sale => sale.SoldAt)
            .ThenByDescending(sale => sale.Id)
            .ToPagedResultAsync(
                sale => new
                {
                    sale.Id,
                    sale.SoldAt,
                    sale.CashierId,
                    CashierName = sale.Cashier.FullName,
                    sale.PaymentMethod,
                    sale.Total,
                    UnitCount = sale.Items.Sum(line => line.Quantity),
                    sale.Status,
                    CanVoid = sale.Status == SaleStatus.Completed
                        && (isAdmin || (sale.CashierId == userId && sale.SoldAt >= voidWindowStart)),
                },
                query,
                cancellationToken);

        var items = page.Items
            .Select(sale => new SaleSummaryDto(
                sale.Id,
                Sale.FormatNumber(sale.Id),
                sale.SoldAt,
                sale.CashierId,
                sale.CashierName,
                sale.PaymentMethod,
                sale.Total,
                sale.UnitCount,
                sale.Status,
                sale.CanVoid))
            .ToList();

        return new SaleSearchResult(
            new PagedResult<SaleSummaryDto>(items, page.Page, page.PageSize, page.TotalCount),
            totals);
    }

    public async Task<GeneratedFile> GetTicketAsync(int id, CancellationToken cancellationToken)
    {
        var sale = await GetAsync(id, cancellationToken);
        var settings = await calendar.GetSettingsAsync(cancellationToken);
        string Money(decimal amount) => MoneyFormatter.Format(amount, settings.CurrencyCode);

        var ticket = new TicketDocument(
            settings.BusinessName,
            settings.TaxId,
            settings.Address,
            settings.Phone,
            settings.TicketFooter,
            sale.Number,
            TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(sale.SoldAt, DateTimeKind.Utc), settings.TimeZone),
            sale.CashierName,
            DisplayNames.For(sale.PaymentMethod),
            sale.Items.Select(item => new TicketLine(item.ProductName, item.Quantity, Money(item.UnitPrice), Money(item.LineTotal))).ToList(),
            Money(sale.Total),
            sale.AmountReceived is { } received ? Money(received) : null,
            sale.ChangeGiven is { } change ? Money(change) : null,
            sale.Status == SaleStatus.Voided);

        return new GeneratedFile(ticketPdfGenerator.Generate(ticket), "application/pdf", $"ticket-{sale.Number}.pdf");
    }

    private bool CanCurrentUserVoid(SaleStatus status, int cashierId, DateTime soldAt) =>
        currentUser.UserId is { } userId
        && SaleVoidPolicy.CanVoid(
            status,
            cashierId,
            soldAt,
            userId,
            currentUser.Role ?? UserRole.Cashier,
            timeProvider.GetUtcDateTime(),
            CashierVoidWindow);

    private async Task EnsureCanBeReplacedAsync(int replacedSaleId, int cashierId, CancellationToken cancellationToken)
    {
        var original = await db.Sales
            .AsNoTracking()
            .Where(sale => sale.Id == replacedSaleId)
            .Select(sale => new { sale.Status, sale.CashierId })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Venta", replacedSaleId);

        if (original.Status != SaleStatus.Voided)
        {
            throw new ConflictException("sale.replace_requires_void", "Solo se puede corregir una venta que ya fue anulada.");
        }

        if (!currentUser.IsAdmin() && original.CashierId != cashierId)
        {
            throw new ForbiddenException("sale.replace_not_allowed", "Solo puedes corregir tus propias ventas.");
        }

        if (await db.Sales.AnyAsync(sale => sale.ReplacesSaleId == replacedSaleId, cancellationToken))
        {
            throw new ConflictException("sale.already_replaced", "Esta venta ya fue corregida con otra venta.");
        }
    }
}
