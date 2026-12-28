using Nepenthes.Domain.Common;
using Nepenthes.Domain.Sales;
using static Nepenthes.Domain.Tests.TestData;

namespace Nepenthes.Domain.Tests;

public sealed class CashShiftTests
{
    private static Sale NewSale(PaymentMethod method, int quantity = 1) =>
        Sale.Create(CashierId, Now, [new SaleLine(Product(price: 2500m, stock: 10), quantity)], method, amountReceived: null);

    [Fact]
    public void ExpectedAmount_FollowsOnlyCash()
    {
        var shift = CashShift.Open(CashierId, 50_000m, Now);

        shift.RegisterSale(NewSale(PaymentMethod.Cash, 2));
        shift.RegisterSale(NewSale(PaymentMethod.Card));
        shift.RegisterSale(NewSale(PaymentMethod.Transfer));
        shift.AddMovement(CashMovementType.In, 10_000m, "Más sencillo", CashierId, Now);
        shift.AddMovement(CashMovementType.Out, 20_000m, "Pago del agua", CashierId, Now);

        shift.ExpectedAmount.ShouldBe(45_000m);
        shift.SalesCount.ShouldBe(3);
    }

    [Theory]
    [InlineData(45_000, 0)]
    [InlineData(44_000, -1_000)]
    [InlineData(47_500, 2_500)]
    public void Close_RecordsWhatIsMissingOrLeftOver(int counted, int difference)
    {
        var shift = CashShift.Open(CashierId, 45_000m, Now);

        shift.Close(counted, "  ", CashierId, Now.AddHours(8));

        shift.IsOpen.ShouldBeFalse();
        shift.Difference.ShouldBe(difference);
        shift.Note.ShouldBeNull();
    }

    [Fact]
    public void ClosedShift_NeverChangesAgain()
    {
        var shift = CashShift.Open(CashierId, 45_000m, Now);
        var sale = NewSale(PaymentMethod.Cash);
        shift.RegisterSale(sale);
        shift.Close(47_500m, null, CashierId, Now);

        Action[] changes =
        [
            () => shift.RegisterSale(NewSale(PaymentMethod.Card)),
            () => shift.RemoveSale(sale),
            () => shift.RefundSale(sale, AdminId, Now),
            () => shift.AddMovement(CashMovementType.In, 1m, "Más sencillo", CashierId, Now),
            () => shift.Close(0m, null, AdminId, Now),
        ];

        changes.ShouldAllBe(change => Should.Throw<DomainException>(change).Code == "cash_shift.closed");
        shift.ExpectedAmount.ShouldBe(47_500m);
    }

    [Fact]
    public void CashCannotLeaveIfItIsNotThere()
    {
        var shift = CashShift.Open(CashierId, 1_000m, Now);

        Should.Throw<DomainException>(() => shift.AddMovement(CashMovementType.Out, 1_001m, "Pago del agua", CashierId, Now))
            .Code.ShouldBe("cash_shift.insufficient_cash");

        shift.Movements.ShouldBeEmpty();
        shift.ExpectedAmount.ShouldBe(1_000m);
    }

    [Fact]
    public void RefundMovements_CanOnlyComeFromAVoidedSale()
    {
        var shift = CashShift.Open(CashierId, 50_000m, Now);

        Should.Throw<DomainException>(() => shift.AddMovement(CashMovementType.Refund, 1_000m, "Devolución", CashierId, Now))
            .Code.ShouldBe("cash_shift.invalid_movement");
    }
}
