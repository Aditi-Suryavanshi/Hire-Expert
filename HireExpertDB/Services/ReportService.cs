using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace HireExpert.Services;

public class ReportService : IReportService
{
    static ReportService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] GenerateExcel(ReportTableData data)
    {
        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("Report");

        worksheet.Cell(1, 1).Value = data.Title;
        worksheet.Cell(1, 1).Style.Font.Bold = true;
        worksheet.Cell(1, 1).Style.Font.FontSize = 15;
        worksheet.Cell(1, 1).Style.Font.FontColor = XLColor.FromHtml("#253047");

        worksheet.Cell(2, 1).Value = data.Subtitle;
        worksheet.Cell(2, 1).Style.Font.FontColor = XLColor.FromHtml("#778096");
        worksheet.Cell(2, 1).Style.Font.Italic = true;

        var headerRow = 4;
        for (var i = 0; i < data.Headers.Count; i++)
        {
            var cell = worksheet.Cell(headerRow, i + 1);
            cell.Value = data.Headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = XLColor.FromHtml("#253047");
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#DCD6F7");
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            cell.Style.Border.OutsideBorderColor = XLColor.FromHtml("#B0D5E8");
        }

        for (var r = 0; r < data.Rows.Count; r++)
        {
            for (var c = 0; c < data.Rows[r].Count; c++)
            {
                var cell = worksheet.Cell(headerRow + 1 + r, c + 1);
                cell.Value = data.Rows[r][c];
                cell.Style.Border.BottomBorder = XLBorderStyleValues.Hair;
                cell.Style.Border.BottomBorderColor = XLColor.FromHtml("#E6E8F0");
                if (r % 2 == 1)
                {
                    cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#F8F9FC");
                }
            }
        }

        worksheet.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    public byte[] GeneratePdf(ReportTableData data)
    {
        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(9).FontColor("#253047"));

                page.Header().PaddingBottom(12).Row(row =>
                {
                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text("HireExpert").FontSize(10).Bold().FontColor("#7A68CE");
                        col.Item().Text(data.Title).FontSize(18).Bold().FontColor("#253047");
                        col.Item().Text(data.Subtitle).FontSize(9).FontColor("#778096");
                    });
                    row.ConstantItem(140).AlignRight().Text($"Generated: {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC")
                        .FontSize(8).FontColor("#778096");
                });

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        foreach (var _ in data.Headers)
                        {
                            columns.RelativeColumn();
                        }
                    });

                    table.Header(header =>
                    {
                        foreach (var h in data.Headers)
                        {
                            header.Cell()
                                .Background("#DCD6F7")
                                .Padding(6)
                                .Text(h)
                                .Bold()
                                .FontColor("#253047");
                        }
                    });

                    for (var i = 0; i < data.Rows.Count; i++)
                    {
                        var bg = i % 2 == 1 ? "#F8F9FC" : "#FFFFFF";
                        foreach (var value in data.Rows[i])
                        {
                            table.Cell()
                                .Background(bg)
                                .BorderBottom(0.5f)
                                .BorderColor("#E6E8F0")
                                .Padding(5)
                                .Text(value);
                        }
                    }

                    if (data.Rows.Count == 0)
                    {
                        table.Cell().ColumnSpan((uint)Math.Max(1, data.Headers.Count))
                            .Padding(16)
                            .AlignCenter()
                            .Text("No records matched the selected criteria.")
                            .FontColor("#778096");
                    }
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("HireExpert Recruitment Platform  •  Page ").FontSize(8).FontColor("#778096");
                    text.CurrentPageNumber().FontSize(8).FontColor("#253047");
                    text.Span(" of ").FontSize(8).FontColor("#778096");
                    text.TotalPages().FontSize(8).FontColor("#253047");
                });
            });
        });

        return doc.GeneratePdf();
    }
}
