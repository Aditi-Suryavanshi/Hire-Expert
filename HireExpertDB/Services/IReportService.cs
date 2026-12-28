namespace HireExpert.Services;

public record ReportTableData(string Title, string Subtitle, List<string> Headers, List<List<string>> Rows);

public interface IReportService
{
    byte[] GenerateExcel(ReportTableData data);
    byte[] GeneratePdf(ReportTableData data);
}
