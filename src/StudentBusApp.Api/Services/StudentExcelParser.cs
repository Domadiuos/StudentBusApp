using ClosedXML.Excel;
using System.Text.RegularExpressions;

namespace StudentBusApp.Api.Services;

public record ParsedStudentRow(int RowNumber, string FullName, string Class, string? Section);

public interface IStudentExcelParser
{
    // Reads the first worksheet. Header rows ("الاسم"/"الفصل"...) can repeat
    // partway through the sheet (one per classroom/room block) — every row
    // is checked, not just the first match, and column positions are
    // re-learned each time a header repeats. Room-label rows ("Room 204")
    // and single-letter garbage rows are skipped and reported as warnings
    // rather than imported as students.
    List<ParsedStudentRow> Parse(Stream excelStream, out List<string> warnings);
}

public class StudentExcelParser : IStudentExcelParser
{
    private static readonly Regex RoomLabelPattern = new(@"^(room|غرفة|روم)\s*\d*$", RegexOptions.IgnoreCase);

    public List<ParsedStudentRow> Parse(Stream excelStream, out List<string> warnings)
    {
        warnings = new List<string>();
        var results = new List<ParsedStudentRow>();

        using var workbook = new XLWorkbook(excelStream);
        var ws = workbook.Worksheets.First();

        var lastCol = ws.LastColumnUsed()?.ColumnNumber() ?? 0;
        var lastRow = ws.LastRowUsed()?.RowNumber() ?? 0;
        if (lastCol == 0 || lastRow == 0)
        {
            warnings.Add("Worksheet appears empty.");
            return results;
        }

        int? nameCol = null, classCol = null, sectionCol = null;

        for (var r = 1; r <= lastRow; r++)
        {
            int? foundName = null, foundClass = null, foundSection = null;
            for (var c = 1; c <= lastCol; c++)
            {
                var text = ws.Cell(r, c).GetString().Trim();
                if (text.Contains("الاسم")) foundName ??= c;
                else if (text == "الفصل") foundClass ??= c;
                else if (text == "القسم" || text == "التخصص") foundSection ??= c;
            }

            // A header row can repeat mid-sheet (new classroom/room block).
            // Re-learn column positions and treat this row as structure,
            // never as a student — checked on every row, not just the first.
            if (foundName is not null && foundClass is not null)
            {
                nameCol = foundName;
                classCol = foundClass;
                sectionCol = foundSection;
                continue;
            }

            if (nameCol is null) continue; // haven't hit the first header yet

            var fullName = ws.Cell(r, nameCol.Value).GetString().Trim();
            if (string.IsNullOrWhiteSpace(fullName)) continue; // blank divider row

            if (RoomLabelPattern.IsMatch(fullName))
            {
                warnings.Add($"Row {r}: skipped room/label row ('{fullName}').");
                continue;
            }

            var words = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length < 2 || words.Any(w => w.Length < 2))
            {
                warnings.Add($"Row {r}: skipped suspicious short/invalid name ('{fullName}') — check manually.");
                continue;
            }

            var className = classCol is not null ? ws.Cell(r, classCol.Value).GetString().Trim() : "";
            var section = sectionCol is not null ? ws.Cell(r, sectionCol.Value).GetString().Trim() : null;

            results.Add(new ParsedStudentRow(r, fullName, className, string.IsNullOrWhiteSpace(section) ? null : section));
        }

        if (nameCol is null)
            warnings.Add("Could not find any header row containing 'الاسم' and 'الفصل'. No rows imported.");
        else if (sectionCol is null)
            warnings.Add("No 'القسم'/'التخصص' column found on the last header seen — Section may be empty for some rows.");

        return results;
    }
}
