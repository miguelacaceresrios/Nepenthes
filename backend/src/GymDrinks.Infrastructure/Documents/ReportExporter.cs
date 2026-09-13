using System.Globalization;
using ClosedXML.Excel;
using GymDrinks.Application.Common.Contracts;
using GymDrinks.Application.Common.Formatting;
using GymDrinks.Application.Reports.Export;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace GymDrinks.Infrastructure.Documents;

internal sealed class ReportExporter : IReportExporter
{
    private const string XlsxContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public GeneratedFile Export(ReportDocument document, ExportFormat format) => format switch
    {
        ExportFormat.Xlsx => new GeneratedFile(RenderExcel(document), XlsxContentType, $"{document.FileNameStem}.xlsx"),
        ExportFormat.Pdf => new GeneratedFile(RenderPdf(document), "application/pdf", $"{document.FileNameStem}.pdf"),
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Formato de exportación no soportado."),
    };

    private static byte[] RenderExcel(ReportDocument document)
    {
        using var workbook = new XLWorkbook();
        var moneyFormat = MoneyFormatter.DecimalsFor(document.CurrencyCode) == 0 ? "#,##0" : "#,##0.00";

        var summary = workbook.Worksheets.Add("Resumen");
        summary.Cell(1, 1).Value = document.Title;
        summary.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(14);
        summary.Cell(2, 1).Value = document.Subtitle;
        summary.Cell(2, 1).Style.Font.SetItalic().Font.SetFontColor(XLColor.Gray);

        var row = 4;
        foreach (var metric in document.Metrics)
        {
            summary.Cell(row, 1).Value = metric.Label;
            summary.Cell(row, 1).Style.Font.SetBold();
            WriteCell(summary.Cell(row, 2), metric.Value, metric.Format, moneyFormat);
            row++;
        }

        summary.Column(1).Width = 40;
        summary.Column(2).Width = 22;

        foreach (var table in document.Tables)
        {
            var sheet = workbook.Worksheets.Add(SheetName(table.Name, workbook));

            for (var column = 0; column < table.Columns.Count; column++)
            {
                var header = sheet.Cell(1, column + 1);
                header.Value = table.Columns[column].Header;
                header.Style.Font.SetBold().Fill.SetBackgroundColor(XLColor.FromHtml("#E2E8F0"));
            }

            for (var rowIndex = 0; rowIndex < table.Rows.Count; rowIndex++)
            {
                var values = table.Rows[rowIndex];
                for (var column = 0; column < table.Columns.Count; column++)
                {
                    WriteCell(sheet.Cell(rowIndex + 2, column + 1), values[column], table.Columns[column].Format, moneyFormat);
                }
            }

            if (table.Rows.Count > 0)
            {
                sheet.Range(1, 1, table.Rows.Count + 1, table.Columns.Count).SetAutoFilter();
            }

            sheet.SheetView.FreezeRows(1);
            sheet.Columns().AdjustToContents(1, 200, 10, 60);
        }

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void WriteCell(IXLCell cell, object? value, ReportColumnFormat format, string moneyFormat)
    {
        switch (value)
        {
            case null:
                return;
            case DateOnly date:
                cell.Value = date.ToDateTime(TimeOnly.MinValue);
                cell.Style.DateFormat.Format = "dd/mm/yyyy";
                return;
            case DateTime dateTime:
                cell.Value = dateTime;
                cell.Style.DateFormat.Format = format == ReportColumnFormat.Date ? "dd/mm/yyyy" : "dd/mm/yyyy hh:mm";
                return;
            case int integer:
                cell.Value = integer;
                cell.Style.NumberFormat.Format = "#,##0";
                return;
            case decimal number:
                cell.Value = number;
                cell.Style.NumberFormat.Format = format switch
                {
                    ReportColumnFormat.Money => moneyFormat,
                    ReportColumnFormat.Percent => "0.00\"%\"",
                    _ => "#,##0.00",
                };
                return;
            default:
                cell.Value = Convert.ToString(value, CultureInfo.InvariantCulture);
                return;
        }
    }

    private static string SheetName(string name, XLWorkbook workbook)
    {
        var invalid = new[] { ':', '\\', '/', '?', '*', '[', ']' };
        var clean = new string(name.Select(character => invalid.Contains(character) ? '-' : character).ToArray());
        clean = clean.Length > 31 ? clean[..31] : clean;

        var candidate = clean;
        for (var suffix = 2; workbook.Worksheets.Contains(candidate); suffix++)
        {
            candidate = $"{clean[..Math.Min(clean.Length, 28)]} {suffix}";
        }

        return candidate;
    }

    private static byte[] RenderPdf(ReportDocument document)
    {
        var culture = MoneyFormatter.CultureFor(document.CurrencyCode);
        var isWide = document.Tables.Any(table => table.Columns.Count > 7);

        return Document.Create(container => container.Page(page =>
        {
            page.Size(isWide ? PageSizes.A4.Landscape() : PageSizes.A4);
            page.Margin(1.5f, Unit.Centimetre);
            page.DefaultTextStyle(style => style.FontSize(9));

            page.Header().Column(column =>
            {
                column.Item().Text(document.Title).FontSize(16).Bold();
                column.Item().Text(document.Subtitle).FontSize(9).FontColor(Colors.Grey.Darken1);
                column.Item().PaddingTop(4).LineHorizontal(1).LineColor(Colors.Grey.Lighten1);
            });

            page.Content().PaddingVertical(10).Column(column =>
            {
                column.Spacing(16);

                if (document.Metrics.Count > 0)
                {
                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(3);
                            columns.RelativeColumn(2);
                        });

                        foreach (var metric in document.Metrics)
                        {
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(metric.Label);
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).AlignRight()
                                .Text(FormatValue(metric.Value, metric.Format, document.CurrencyCode, culture)).Bold();
                        }
                    });
                }

                foreach (var reportTable in document.Tables)
                {
                    column.Item().Column(section =>
                    {
                        section.Spacing(4);
                        section.Item().Text(reportTable.Name).FontSize(12).Bold();

                        if (reportTable.Rows.Count == 0)
                        {
                            section.Item().Text("Sin datos para el periodo.").Italic().FontColor(Colors.Grey.Darken1);
                            return;
                        }

                        section.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                foreach (var reportColumn in reportTable.Columns)
                                {
                                    if (reportColumn.Format == ReportColumnFormat.Text)
                                    {
                                        columns.RelativeColumn(2);
                                    }
                                    else
                                    {
                                        columns.RelativeColumn();
                                    }
                                }
                            });

                            table.Header(header =>
                            {
                                foreach (var reportColumn in reportTable.Columns)
                                {
                                    var cell = header.Cell().Background(Colors.Grey.Lighten3).Padding(4);
                                    (IsNumeric(reportColumn.Format) ? cell.AlignRight() : cell).Text(reportColumn.Header).Bold();
                                }
                            });

                            foreach (var values in reportTable.Rows)
                            {
                                for (var index = 0; index < reportTable.Columns.Count; index++)
                                {
                                    var format = reportTable.Columns[index].Format;
                                    var cell = table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4);
                                    (IsNumeric(format) ? cell.AlignRight() : cell)
                                        .Text(FormatValue(values[index], format, document.CurrencyCode, culture));
                                }
                            }
                        });
                    });
                }
            });

            page.Footer().AlignRight().Text(text =>
            {
                text.Span("Página ");
                text.CurrentPageNumber();
                text.Span(" de ");
                text.TotalPages();
            });
        })).GeneratePdf();
    }

    private static bool IsNumeric(ReportColumnFormat format) =>
        format is ReportColumnFormat.Integer or ReportColumnFormat.Decimal or ReportColumnFormat.Money or ReportColumnFormat.Percent;

    private static string FormatValue(object? value, ReportColumnFormat format, string currencyCode, CultureInfo culture) => value switch
    {
        null => "—",
        DateOnly date => date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
        DateTime dateTime => dateTime.ToString(format == ReportColumnFormat.Date ? "dd/MM/yyyy" : "dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture),
        decimal money when format == ReportColumnFormat.Money => MoneyFormatter.Format(money, currencyCode),
        decimal percent when format == ReportColumnFormat.Percent => $"{percent.ToString("0.##", culture)} %",
        decimal number => number.ToString("#,##0.##", culture),
        int integer => integer.ToString("#,##0", culture),
        _ => Convert.ToString(value, culture) ?? string.Empty,
    };
}
