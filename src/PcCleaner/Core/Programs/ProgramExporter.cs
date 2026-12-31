using System.IO;
using System.Text;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace PcCleaner.Core.Programs;

/// <summary>Sparar programlistan som CSV (för Excel) eller PDF.</summary>
public static class ProgramExporter
{
    private static readonly string[] Headers = [L.T("Namn", "Name"), L.T("Utgivare", "Publisher"), "Version", L.T("Typ", "Type"), L.T("Installerat", "Installed"), L.T("Storlek", "Size")];

    /// <summary>Semikolon som avgränsare och UTF-8 med BOM, så att svenska Excel öppnar filen rätt.</summary>
    public static void SaveCsv(IEnumerable<InstalledProgram> programs, string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(';', Headers));
        foreach (var p in programs)
        {
            sb.AppendLine(string.Join(';', Row(p).Select(Escape)));
        }

        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    public static void SavePdf(IReadOnlyList<InstalledProgram> programs, string path)
    {
        QuestPDF.Settings.License = LicenseType.Community;

        long total = programs.Sum(p => p.SizeBytes ?? 0);
        string subtitle = L.T($"{Environment.MachineName} · {DateTime.Now:yyyy-MM-dd HH:mm} · {programs.Count} program · cirka {ByteSize.Format(total)}", $"{Environment.MachineName} · {DateTime.Now:yyyy-MM-dd HH:mm} · {programs.Count} programs · about {ByteSize.Format(total)}");

        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(9));

                page.Header().Column(column =>
                {
                    column.Item().Text(L.T("Installerade program", "Installed programs")).FontSize(18).SemiBold();
                    column.Item().Text(subtitle).FontColor(Colors.Grey.Darken1);
                });

                page.Content().PaddingTop(12).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn(3);
                        columns.RelativeColumn(2);
                        columns.RelativeColumn(1.2f);
                        columns.ConstantColumn(60);
                        columns.ConstantColumn(70);
                        columns.ConstantColumn(60);
                    });

                    table.Header(header =>
                    {
                        foreach (string title in Headers)
                        {
                            header.Cell().Element(HeaderCell).Text(title).SemiBold();
                        }
                    });

                    foreach (var program in programs)
                    {
                        foreach (string value in Row(program))
                        {
                            table.Cell().Element(Cell).Text(value);
                        }
                    }
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span(L.T("PcCleaner · sida ", "PcCleaner · page "));
                    text.CurrentPageNumber();
                    text.Span(L.T(" av ", " of "));
                    text.TotalPages();
                });
            });
        }).GeneratePdf(path);
    }

    private static IContainer HeaderCell(IContainer container) =>
        container.BorderBottom(1).BorderColor(Colors.Grey.Darken1).PaddingVertical(4).PaddingHorizontal(4);

    private static IContainer Cell(IContainer container) =>
        container.BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(3).PaddingHorizontal(4);

    private static IEnumerable<string> Row(InstalledProgram p) =>
    [
        p.Name,
        p.Publisher ?? "",
        p.Version ?? "",
        p.KindText,
        p.InstallDate?.ToString("yyyy-MM-dd") ?? "",
        p.SizeText,
    ];

    private static string Escape(string value) =>
        value.IndexOfAny([';', '"', '\n', '\r']) >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
}
