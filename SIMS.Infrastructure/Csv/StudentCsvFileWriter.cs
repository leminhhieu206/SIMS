using System.Text;

namespace SIMS.Infrastructure.Csv;

public static class StudentCsvFileWriter
{
    // UTF-8 BOM supports Vietnamese text when opening the download in Excel.
    public static byte[] Write(IEnumerable<CsvStudent> students)
    {
        var csv = new StringBuilder("StudentId,FullName,Department,DateOfBirth\r\n");
        foreach (var student in students)
        {
            csv.Append(Cell(student.StudentId)).Append(',')
                .Append(Cell(student.FullName)).Append(',')
                .Append(Cell(student.Department)).Append(',')
                .Append(Cell(student.DateOfBirth)).Append("\r\n");
        }
        var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        return encoding.GetPreamble().Concat(encoding.GetBytes(csv.ToString())).ToArray();
    }

    private static string Cell(string? value)
    {
        value ??= string.Empty;
        var trimmed = value.TrimStart();
        // Protect spreadsheet users against formula injection, as in the original export.
        if ((trimmed.Length > 0 && "=+-@".Contains(trimmed[0])) ||
            (value.Length > 0 && char.IsControl(value[0])))
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
