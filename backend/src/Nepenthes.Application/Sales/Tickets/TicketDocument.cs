namespace Nepenthes.Application.Sales.Tickets;

public interface ITicketPdfGenerator
{
    byte[] Generate(TicketDocument ticket);
}

/// <summary>Ticket no fiscal con los montos ya formateados en la moneda del negocio.</summary>
public sealed record TicketDocument(
    string BusinessName,
    string? TaxId,
    string? Address,
    string? Phone,
    string? Footer,
    string SaleNumber,
    DateTime SoldAtLocal,
    string CashierName,
    string PaymentMethod,
    IReadOnlyList<TicketLine> Lines,
    string Total,
    string? AmountReceived,
    string? ChangeGiven,
    bool IsVoided);

public sealed record TicketLine(string ProductName, int Quantity, string UnitPrice, string LineTotal);
