using GymDrinks.Application.Common.Contracts;

namespace GymDrinks.Application.Reports.Export;

public interface IReportExporter
{
    GeneratedFile Export(ReportDocument document, ExportFormat format);
}

public enum ExportFormat
{
    Xlsx = 1,
    Pdf = 2,
}

/// <summary>Representación tabular e independiente del formato de cualquier reporte exportable.</summary>
public sealed record ReportDocument(
    string Title,
    string Subtitle,
    string FileNameStem,
    string CurrencyCode,
    IReadOnlyList<ReportMetric> Metrics,
    IReadOnlyList<ReportTable> Tables);

public sealed record ReportMetric(string Label, object Value, ReportColumnFormat Format);

public sealed record ReportTable(string Name, IReadOnlyList<ReportColumn> Columns, IReadOnlyList<object?[]> Rows);

public sealed record ReportColumn(string Header, ReportColumnFormat Format = ReportColumnFormat.Text);

public enum ReportColumnFormat
{
    Text,
    Integer,
    Decimal,
    Money,
    Percent,
    Date,
    DateTime,
}
