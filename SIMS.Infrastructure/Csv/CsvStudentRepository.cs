namespace SIMS.Infrastructure.Csv;

// Read-only repository for one uploaded CSV snapshot. SQL writes are separate.
public interface IStudentCsvRepository
{
    int Count { get; }
    List<CsvStudent> Search(string? query);
}

public sealed class CsvStudentRepository(StudentCsvDataset dataset) : IStudentCsvRepository
{
    public int Count => dataset.Count;
    public List<CsvStudent> Search(string? query) => dataset.Search(query);

    public static CsvStudentRepository Read(Stream stream) => new(StudentCsvDataset.Read(stream));
}

// Decorator: wraps the same interface and caches the most recent query per upload.
// A new upload creates a new decorator, so old file results cannot become stale.
public sealed class CachingStudentRepository(IStudentCsvRepository inner) : IStudentCsvRepository
{
    private readonly object gate = new();
    private string? lastQuery;
    private List<CsvStudent>? lastResults;
    public int Count => inner.Count;

    public List<CsvStudent> Search(string? query)
    {
        string term = query?.Trim() ?? "";
        lock (gate)
        {
            if (lastResults is null || !string.Equals(lastQuery, term, StringComparison.OrdinalIgnoreCase))
            {
                lastResults = new List<CsvStudent>(inner.Search(term));
                lastQuery = term;
            }
            // The caller may sort the returned list without mutating the cache.
            return new List<CsvStudent>(lastResults);
        }
    }
}
