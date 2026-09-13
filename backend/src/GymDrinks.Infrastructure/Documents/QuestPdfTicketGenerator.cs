using System.Globalization;
using GymDrinks.Application.Sales.Tickets;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace GymDrinks.Infrastructure.Documents;

/// <summary>Ticket de 80 mm de ancho y alto continuo, apto para impresora térmica o para descargar.</summary>
internal sealed class QuestPdfTicketGenerator : ITicketPdfGenerator
{
    public byte[] Generate(TicketDocument ticket) =>
        Document.Create(container => container.Page(page =>
        {
            page.ContinuousSize(80, Unit.Millimetre);
            page.Margin(4, Unit.Millimetre);
            page.DefaultTextStyle(style => style.FontSize(8).FontColor(Colors.Black));

            page.Content().Column(column =>
            {
                column.Spacing(2);

                column.Item().AlignCenter().Text(ticket.BusinessName).Bold().FontSize(11);
                AddCenteredLine(column, ticket.TaxId is null ? null : $"NIT: {ticket.TaxId}");
                AddCenteredLine(column, ticket.Address);
                AddCenteredLine(column, ticket.Phone is null ? null : $"Tel: {ticket.Phone}");

                Divider(column);

                if (ticket.IsVoided)
                {
                    column.Item().AlignCenter().Text("*** VENTA ANULADA ***").Bold().FontSize(10);
                }

                column.Item().Text($"Venta: {ticket.SaleNumber}").Bold();
                column.Item().Text($"Fecha: {ticket.SoldAtLocal.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)}");
                column.Item().Text($"Atendió: {ticket.CashierName}");

                Divider(column);

                column.Item().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(5);
                        columns.RelativeColumn(1.2f);
                        columns.RelativeColumn(3);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Text("Producto").Bold();
                        header.Cell().AlignRight().Text("Cant.").Bold();
                        header.Cell().AlignRight().Text("Total").Bold();
                    });

                    foreach (var line in ticket.Lines)
                    {
                        table.Cell().PaddingTop(2).Text(text =>
                        {
                            text.Line(line.ProductName);
                            text.Span($"{line.UnitPrice} c/u").FontSize(7).FontColor(Colors.Grey.Darken2);
                        });
                        table.Cell().PaddingTop(2).AlignRight().Text(line.Quantity.ToString(CultureInfo.InvariantCulture));
                        table.Cell().PaddingTop(2).AlignRight().Text(line.LineTotal);
                    }
                });

                Divider(column);

                column.Item().Row(row =>
                {
                    row.RelativeItem().Text("TOTAL").Bold().FontSize(11);
                    row.AutoItem().Text(ticket.Total).Bold().FontSize(11);
                });

                AddAmountRow(column, "Método de pago", ticket.PaymentMethod);
                AddAmountRow(column, "Recibido", ticket.AmountReceived);
                AddAmountRow(column, "Cambio", ticket.ChangeGiven);

                Divider(column);

                AddCenteredLine(column, ticket.Footer);
                column.Item().AlignCenter().Text("Documento no fiscal").FontSize(7).FontColor(Colors.Grey.Darken2);
            });
        })).GeneratePdf();

    private static void AddCenteredLine(ColumnDescriptor column, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            column.Item().AlignCenter().Text(value);
        }
    }

    private static void AddAmountRow(ColumnDescriptor column, string label, string? value)
    {
        if (value is null)
        {
            return;
        }

        column.Item().Row(row =>
        {
            row.RelativeItem().Text(label);
            row.AutoItem().Text(value);
        });
    }

    private static void Divider(ColumnDescriptor column) =>
        column.Item().PaddingVertical(2).LineHorizontal(0.5f).LineColor(Colors.Grey.Darken1);
}
