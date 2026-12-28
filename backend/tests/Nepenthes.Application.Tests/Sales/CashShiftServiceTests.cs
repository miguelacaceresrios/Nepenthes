using Nepenthes.Application.Common.Exceptions;
using Nepenthes.Application.Sales;
using Nepenthes.Application.Sales.CashShifts;
using Nepenthes.Application.Tests.Support;
using Nepenthes.Domain.Auditing;
using Nepenthes.Domain.Sales;
using Microsoft.EntityFrameworkCore;

namespace Nepenthes.Application.Tests.Sales;

public sealed class CashShiftServiceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<SaleDetailDto> SellAsync(TestDatabase database, PaymentMethod method, int quantity = 1)
    {
        var product = await database.Context.Products.FirstOrDefaultAsync(Ct)
            ?? await database.AddProductAsync("AGU-600", 1000m, 2500m, stock: 100, minimumStock: 0);
        return await database.CreateSaleService().RegisterAsync(
            new RegisterSaleRequest([new SaleItemRequest(product.Id, quantity)], method, null, null), Ct);
    }

    [Fact]
    public async Task Close_ComparesTheCountWithEveryCashOperationOfTheShift()
    {
        await using var database = await TestDatabase.CreateAsync();
        database.SignInAsCashier();
        var shifts = database.CreateCashShiftService();
        await SellAsync(database, PaymentMethod.Cash, 4);
        await SellAsync(database, PaymentMethod.Card, 2);
        var voided = await SellAsync(database, PaymentMethod.Cash);
        await database.CreateSaleService().VoidAsync(voided.Id, new VoidSaleRequest("Cliente se arrepintió"), Ct);
        await shifts.AddMovementAsync(new CashMovementRequest(CashMovementType.Out, 15_000m, "Pago del domicilio"), Ct);
        var current = await shifts.GetCurrentAsync(Ct);

        var closed = await shifts.CloseAsync(current!.Id, new CloseCashShiftRequest(44_000m, "Di mal un cambio"), Ct);

        // 50.000 de base + 10.000 en efectivo − 15.000 = 45.000
        closed.Shift.ExpectedAmount.ShouldBe(45_000m);
        closed.Shift.Difference.ShouldBe(-1_000m);
        closed.Shift.SalesCount.ShouldBe(2);
        closed.Totals.ShouldBe([
            new CashShiftMethodTotalDto(PaymentMethod.Cash, 1, 10_000m),
            new CashShiftMethodTotalDto(PaymentMethod.Card, 1, 5_000m),
        ]);
        (await shifts.GetCurrentAsync(Ct)).ShouldBeNull();
        (await database.Context.AuditLogs.AsNoTracking().OrderBy(log => log.Id).Select(log => log.Action).ToListAsync(Ct))
            .ShouldBe([AuditAction.SaleVoided, AuditAction.CashMovementRecorded, AuditAction.CashShiftClosed]);
    }

    [Fact]
    public async Task OpenShift_HidesTheExpectedCashFromWhoeverIsGoingToCountIt()
    {
        await using var database = await TestDatabase.CreateAsync();
        database.SignInAsCashier();
        var shifts = database.CreateCashShiftService();

        var own = await shifts.GetCurrentAsync(Ct);
        own!.ExpectedAmount.ShouldBeNull();
        (await shifts.GetAsync(own.Id, Ct)).Totals.ShouldBeNull();

        database.SignInAsAdmin();
        (await shifts.GetAsync(own.Id, Ct)).Shift.ExpectedAmount.ShouldBe(TestDatabase.OpeningAmount);
    }

    [Fact]
    public async Task WithoutAnOpenShift_ThereAreNoSales()
    {
        await using var database = await TestDatabase.CreateAsync();
        database.SignInAsCashier();
        var shifts = database.CreateCashShiftService();
        await shifts.CloseAsync((await shifts.GetCurrentAsync(Ct))!.Id, new CloseCashShiftRequest(50_000m, null), Ct);

        (await Should.ThrowAsync<ConflictException>(() => SellAsync(database, PaymentMethod.Card))).Code.ShouldBe("cash_shift.required");

        await using var verification = database.CreateContext();
        (await verification.Products.SingleAsync(Ct)).CurrentStock.ShouldBe(100);
    }

    [Fact]
    public async Task VoidingASaleOfAClosedShift_TakesTheCashFromTheCurrentOneAndLeavesTheClosedOneIntact()
    {
        await using var database = await TestDatabase.CreateAsync();
        database.SignInAsCashier();
        var shifts = database.CreateCashShiftService();
        var sale = await SellAsync(database, PaymentMethod.Cash, 2);
        var closedId = (await shifts.GetCurrentAsync(Ct))!.Id;
        await shifts.CloseAsync(closedId, new CloseCashShiftRequest(55_000m, null), Ct);
        database.Time.Advance(TimeSpan.FromMinutes(1));
        var sales = database.CreateSaleService();

        (await Should.ThrowAsync<ConflictException>(() => sales.VoidAsync(sale.Id, new VoidSaleRequest("Producto vencido"), Ct)))
            .Code.ShouldBe("cash_shift.required");
        database.Context.ChangeTracker.Clear();
        var next = await shifts.OpenAsync(new OpenCashShiftRequest(20_000m), Ct);
        await sales.VoidAsync(sale.Id, new VoidSaleRequest("Producto vencido"), Ct);

        var closed = await shifts.GetAsync(closedId, Ct);
        closed.Shift.ExpectedAmount.ShouldBe(55_000m);
        closed.Shift.Difference.ShouldBe(0m);
        closed.Totals!.ShouldHaveSingleItem().Total.ShouldBe(5_000m);

        var refund = (await shifts.GetAsync(next.Id, Ct)).Movements.ShouldHaveSingleItem();
        refund.Type.ShouldBe(CashMovementType.Refund);
        refund.Amount.ShouldBe(5_000m);
        (await shifts.CloseAsync(next.Id, new CloseCashShiftRequest(15_000m, null), Ct)).Shift.Difference.ShouldBe(0m);
    }

    [Fact]
    public async Task Cashier_CannotOpenTwoShiftsNorTouchSomeoneElses()
    {
        await using var database = await TestDatabase.CreateAsync();
        var shifts = database.CreateCashShiftService();
        var adminShift = await shifts.GetCurrentAsync(Ct);
        database.SignInAsCashier();

        (await Should.ThrowAsync<ConflictException>(() => shifts.OpenAsync(new OpenCashShiftRequest(0), Ct))).Code.ShouldBe("cash_shift.already_open");
        await Should.ThrowAsync<ForbiddenException>(() => shifts.GetAsync(adminShift!.Id, Ct));
        await Should.ThrowAsync<ForbiddenException>(() => shifts.CloseAsync(adminShift!.Id, new CloseCashShiftRequest(0, null), Ct));
        (await shifts.SearchAsync(new CashShiftSearchQuery(), Ct)).Items.ShouldHaveSingleItem().CashierId.ShouldBe(database.CashierId);
    }

    [Fact]
    public async Task Admin_CanCloseAnAbandonedShift()
    {
        await using var database = await TestDatabase.CreateAsync();
        database.SignInAsCashier();
        var shifts = database.CreateCashShiftService();
        var abandoned = await shifts.GetCurrentAsync(Ct);

        database.SignInAsAdmin();
        var closed = await shifts.CloseAsync(abandoned!.Id, new CloseCashShiftRequest(50_000m, "Se fue sin cerrar"), Ct);

        closed.Shift.ClosedByName.ShouldBe("Admin");
        closed.Shift.CashierName.ShouldBe("Cajero");
    }
}
