using Nepenthes.Application.Common.Abstractions;
using Nepenthes.Application.Common.Auditing;
using Nepenthes.Application.Common.Contracts;
using Nepenthes.Application.Common.Exceptions;
using Nepenthes.Application.Common.Formatting;
using Nepenthes.Application.Common.Options;
using Nepenthes.Application.Common.Paging;
using Nepenthes.Application.Common.Persistence;
using Nepenthes.Application.Common.Time;
using Nepenthes.Application.Inventory.Alerts;
using Nepenthes.Application.Sales.CashShifts;
using Nepenthes.Application.Sales.Tickets;
using Nepenthes.Domain.Auditing;
using Nepenthes.Domain.Common;
using Nepenthes.Domain.Identity;
using Nepenthes.Domain.Sales;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Nepenthes.Application.Sales;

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

    /// <summary>
    /// Registra la venta. Si llega otra vez el mismo <see cref="RegisterSaleRequest.RequestId"/>, por ejemplo
    /// porque se perdió la respuesta, devuelve la venta ya registrada sin volver a descontar stock.
    /// </summary>
    public async Task<SaleDetailDto> RegisterAsync(RegisterSaleRequest request, CancellationToken cancellationToken)
    {
        int saleId;
        try
        {
            saleId = await FindByRequestAsync(request, cancellationToken) ?? await CreateAsync(request, cancellationToken);
        }
        catch (Exception exception) when (request.RequestId is not null && exception is (DomainException or AppException or DbUpdateException))
        {
            // Dos envíos simultáneos del mismo cobro: el segundo choca con el índice único, o con el stock
            // que acaba de gastar el primero. Si el primero quedó registrado, esa es la respuesta.
            db.ChangeTracker.Clear();
            if (await FindByRequestAsync(request, cancellationToken) is not { } registeredId)
            {
                throw;
            }

            saleId = registeredId;
        }

        return await GetAsync(saleId, cancellationToken);
    }

    private Task<int> CreateAsync(RegisterSaleRequest request, CancellationToken cancellationToken) =>
        ConcurrencyRetry.ExecuteAsync(db, async () =>
        {
            var cashierId = currentUser.RequireUserId();

            if (request.ReplacesSaleId is { } replacedSaleId)
            {
                await EnsureCanBeReplacedAsync(replacedSaleId, cashierId, cancellationToken);
            }

            var shift = await db.RequireOpenShiftAsync(cashierId, cancellationToken);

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
                request.ReplacesSaleId,
                request.RequestId);

            shift.RegisterSale(sale);
            db.Sales.Add(sale);
            await stockAlertEvaluator.EvaluateAsync(products.Values, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);

            return sale.Id;
        });

    private async Task<int?> FindByRequestAsync(RegisterSaleRequest request, CancellationToken cancellationToken)
    {
        if (request.RequestId is not { } requestId)
        {
            return null;
        }

        var sale = await db.Sales
            .AsNoTracking()
            .Where(item => item.RequestId == requestId)
            .Select(item => new
            {
                item.Id,
                item.CashierId,
                item.PaymentMethod,
                item.AmountReceived,
                item.Total,
                Items = item.Items.Select(line => new { line.ProductId, line.Quantity }).ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (sale is null)
        {
            return null;
        }

        if (sale.CashierId != currentUser.RequireUserId())
        {
            throw new ConflictException("sale.request_reused", "El identificador de este cobro ya fue usado. Vacía la venta e intenta de nuevo.");
        }

        var requested = request.Items
            .GroupBy(item => item.ProductId)
            .ToDictionary(group => group.Key, group => group.Sum(item => item.Quantity));
        var isSameSale = sale.PaymentMethod == request.PaymentMethod
            && (request.PaymentMethod != PaymentMethod.Cash || sale.AmountReceived == (request.AmountReceived ?? sale.Total))
            && sale.Items.Count == requested.Count
            && sale.Items.All(line => requested.GetValueOrDefault(line.ProductId) == line.Quantity);

        return isSameSale
            ? sale.Id
            : throw new ConflictException(
                "sale.request_reused",
                $"Este cobro ya quedó registrado como {Sale.FormatNumber(sale.Id)}. Revísalo en Mis ventas y vacía la venta actual antes de hacer otra.");
    }

    public async Task<SaleDetailDto> VoidAsync(int id, VoidSaleRequest request, CancellationToken cancellationToken)
    {
        await ConcurrencyRetry.ExecuteAsync(db, async () =>
        {
            var sale = await db.Sales
                .Include(item => item.Items)
                .ThenInclude(item => item.Product)
                .Include(item => item.CashShift)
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
            await ReturnPaymentAsync(sale, userId, now, cancellationToken);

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

    /// <summary>
    /// Si el turno de la venta sigue abierto, la venta sale de esa caja. Si ya cerró, su cuenta no se toca:
    /// el efectivo sale del turno abierto de quien anula.
    /// </summary>
    private async Task ReturnPaymentAsync(Sale sale, int userId, DateTime now, CancellationToken cancellationToken)
    {
        if (sale.CashShift is { IsOpen: true } openShift)
        {
            openShift.RemoveSale(sale);
        }
        else if (sale.PaymentMethod == PaymentMethod.Cash)
        {
            var shift = await db.RequireOpenShiftAsync(userId, cancellationToken);
            shift.RefundSale(sale, userId, now);
        }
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
