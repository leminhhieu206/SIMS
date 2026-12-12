using System.Text;
using SIMS.Domain.Factories;
using SIMS.Infrastructure.Csv;

namespace SIMS.Tests;

public class DesignPatternTests
{
    [Fact]
    public void StudentFactoryCreatesNormalizedAccountWithStudentRole()
    {
        UserFactory factory = new StudentFactory();
        var user = factory.CreateUser("  SE001  ", " Le ", " Minh Hieu ");
        Assert.Equal("se001@sims.com", user.Email);
        Assert.Equal(user.Email, user.UserName);
        Assert.Equal("Le", user.FirstName);
        Assert.Equal("Minh Hieu", user.LastName);
        Assert.True(user.EmailConfirmed);
        Assert.Equal("Student", factory.Role);
    }

    [Fact]
    public void FacultyFactoryUsesProvidedEmailAndFacultyRole()
    {
        UserFactory factory = new FacultyFactory();
        var user = factory.CreateUser("faculty@sims.com", "John", "Doe");
        Assert.Equal("faculty@sims.com", user.Email);
        Assert.Equal("Faculty", factory.Role);
    }

    [Fact]
    public void DecoratorCachesNormalizedQueryAndProtectsSourceOrder()
    {
        var inner = new CountingRepository();
        IStudentCsvRepository cached = new CachingStudentRepository(inner);
        Assert.Equal(2, cached.Count);
        var first = cached.Search(" anh ");
        StudentCsvDataset.Sort(first, "id");
        Assert.Equal(new[] { "A", "B" }, first.Select(r => r.StudentId));
        first.Clear();
        Assert.Equal(new[] { "B", "A" }, cached.Search("ANH").Select(r => r.StudentId));
        Assert.Equal(1, inner.SearchCalls);
        Assert.Empty(cached.Search("missing"));
        Assert.Equal(2, inner.SearchCalls);
        Assert.Empty(cached.Search("MISSING"));
        Assert.Equal(2, inner.SearchCalls);
        Assert.Equal(2, cached.Search("anh").Count);
        Assert.Equal(3, inner.SearchCalls);
    }

    [Fact]
    public void NewUploadDoesNotReuseOldCachedResults()
    {
        var first = new CachingStudentRepository(new CountingRepository());
        Assert.Equal(2, first.Search("anh").Count);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("StudentId,FullName,Department\nC,Anh,SE"));
        var second = new CachingStudentRepository(CsvStudentRepository.Read(stream));
        Assert.Equal("C", Assert.Single(second.Search("anh")).StudentId);
    }

    [Fact]
    public void StrategyChoosesAlgorithmByResultSizeAndOrder()
    {
        Assert.IsType<OriginalOrderSortStrategy>(CsvSortStrategies.ForOrder("original", 1010));
        Assert.IsType<InsertionSortStrategy>(CsvSortStrategies.ForOrder("name", 32));
        Assert.IsType<MergeSortStrategy>(CsvSortStrategies.ForOrder("name", 33));
    }

    [Theory]
    [InlineData("id", false, false)]
    [InlineData("id-desc", false, true)]
    [InlineData("name", true, false)]
    [InlineData("name-desc", true, true)]
    public void BothSortStrategiesMatchStableReferenceOrdering(string order, bool byName, bool descending)
    {
        var rows = Enumerable.Range(1, 1010).Reverse()
            .Select(i => new CsvStudent($"DM{i:D5}", $"Name {i % 17:D2}", "SE")).ToList();
        Func<CsvStudent, string> key = row => byName ? row.FullName : row.StudentId;
        var expected = (descending ? rows.OrderByDescending(key, StringComparer.OrdinalIgnoreCase)
            : rows.OrderBy(key, StringComparer.OrdinalIgnoreCase)).ToArray();
        var merge = rows.ToList();
        StudentCsvDataset.Sort(merge, order);
        Assert.Equal(expected, merge.ToArray());
        var small = rows.Take(32).ToList();
        var expectedSmall = (descending ? small.OrderByDescending(key, StringComparer.OrdinalIgnoreCase)
            : small.OrderBy(key, StringComparer.OrdinalIgnoreCase)).ToArray();
        StudentCsvDataset.Sort(small, order);
        Assert.Equal(expectedSmall, small.ToArray());
    }

    [Fact]
    public void CsvWriterRoundTripsQuotedVietnameseFieldsAndBirthDate()
    {
        var row = new CsvStudent("DM001", "Nguyễn, \"Minh\" Anh", "SE", "2004-02-29");
        using var stream = new MemoryStream(StudentCsvFileWriter.Write(new[] { row }));
        var data = StudentCsvDataset.Read(stream);
        Assert.Equal(row, Assert.Single(data.Search("DM001")));
    }

    [Fact]
    public void CsvWriterEscapesSpreadsheetFormulas()
    {
        var row = new CsvStudent("DM001", "=1+1", "SE");
        using var stream = new MemoryStream(StudentCsvFileWriter.Write(new[] { row }));
        Assert.Equal("'=1+1", Assert.Single(StudentCsvDataset.Read(stream).Search("")).FullName);
    }

    private sealed class CountingRepository : IStudentCsvRepository
    {
        private readonly List<CsvStudent> rows = new() { new("B", "Anh", "SE"), new("A", "ANH", "SE") };
        public int Count => rows.Count;
        public int SearchCalls { get; private set; }
        public List<CsvStudent> Search(string? query)
        {
            SearchCalls++;
            return rows.Where(r => r.FullName.Contains(query ?? "", StringComparison.OrdinalIgnoreCase)).ToList();
        }
    }
}
