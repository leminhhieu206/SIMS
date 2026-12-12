using System.Text;
using Microsoft.VisualBasic.FileIO;

namespace SIMS.Infrastructure.Csv;

public sealed record CsvStudent(string StudentId, string FullName, string Department, string DateOfBirth = "");

public sealed class StudentCsvDataset
{
    private readonly List<CsvStudent> rows;
    private StudentCsvDataset(List<CsvStudent> rows) => this.rows = rows;
    public int Count => rows.Count;

    public static StudentCsvDataset Read(Stream stream)
    {
        using var parser = new TextFieldParser(stream, new UTF8Encoding(false, true), true, true)
        {
            TextFieldType = FieldType.Delimited,
            HasFieldsEnclosedInQuotes = true
        };
        parser.SetDelimiters(",");
        try
        {
            string[] columns = parser.ReadFields() ?? Array.Empty<string>();
            string[] required = { "StudentId", "FullName", "Department" };
            var indexes = required.Select(name => Array.FindIndex(columns,
                column => string.Equals(name, column.Trim(), StringComparison.OrdinalIgnoreCase))).ToArray();
            int dob = Array.FindIndex(columns, name => name.Trim().Equals("DateOfBirth", StringComparison.OrdinalIgnoreCase));
            if (indexes.Contains(-1) || columns.Length != required.Length + (dob >= 0 ? 1 : 0))
                throw new InvalidDataException("CSV cần StudentId, FullName, Department. Có thể thêm cột DateOfBirth (yyyy-MM-dd).");

            var rows = new List<CsvStudent>();
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (!parser.EndOfData)
            {
                var fields = parser.ReadFields();
                if (fields is null) break;
                int record = rows.Count + 1;
                if (record > 20000)
                    throw new InvalidDataException("Mỗi lần nạp tối đa 20.000 bản ghi.");
                if (fields.Length != columns.Length)
                    throw new InvalidDataException($"Bản ghi {record} có sai số cột.");
                var student = new CsvStudent(fields[indexes[0]].Trim(), fields[indexes[1]].Trim(), fields[indexes[2]].Trim(),
                    dob >= 0 ? fields[dob].Trim() : "");
                if (student.StudentId.Length == 0 || student.FullName.Length == 0)
                    throw new InvalidDataException($"Bản ghi {record} thiếu mã hoặc họ tên.");
                if (!ids.Add(student.StudentId))
                    throw new InvalidDataException($"Bản ghi {record} trùng mã sinh viên.");
                rows.Add(student);
            }
            return new StudentCsvDataset(rows);
        }
        catch (MalformedLineException ex)
        {
            throw new InvalidDataException($"Sai định dạng CSV gần dòng {parser.ErrorLineNumber}.", ex);
        }
        catch (DecoderFallbackException ex)
        {
            throw new InvalidDataException("Hãy lưu tệp CSV bằng UTF-8.", ex);
        }
    }

    public List<CsvStudent> Search(string? query)
    {
        var term = query?.Trim() ?? "";
        return rows.Where(row => row.StudentId.Contains(term, StringComparison.OrdinalIgnoreCase)
            || row.FullName.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    public static void Sort(List<CsvStudent> results, string order) =>
        CsvSortStrategies.ForOrder(order, results.Count).Sort(results);
}
