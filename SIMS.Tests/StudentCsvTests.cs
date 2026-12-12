using System.Text;
using SIMS.Infrastructure.Csv;

namespace SIMS.Tests;

public class StudentCsvTests
{
    private static StudentCsvDataset Read(string text)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
        return StudentCsvDataset.Read(stream);
    }

    [Fact]
    public void AcceptsOptionalBirthDateAndKeepsThreeColumnExportsReadable()
    {
        var extended = Read("DateOfBirth,Department,FullName,StudentId\n2004-02-29,IT,Le Minh,DM01");
        Assert.Equal("2004-02-29", Assert.Single(extended.Search("DM01")).DateOfBirth);
        var legacy = Read("StudentId,FullName,Department\nDM01,Le Minh,IT");
        Assert.Equal("", Assert.Single(legacy.Search("DM01")).DateOfBirth);
    }

    [Fact]
    public void ReadsQuotedFieldsAndReorderedColumns()
    {
        var data = Read("Department,StudentId,FullName\nIT,B01,\"Le, \"\"An\"\"\nMinh\"");
        Assert.Equal("Le, \"An\"\nMinh", Assert.Single(data.Search("b01")).FullName.Replace("\r\n", "\n"));
    }

    [Theory]
    [InlineData("StudentId,FullName,Other\nA,An,IT")]
    [InlineData("StudentId,FullName,Department\na,An,IT\nA,Binh,IT")]
    [InlineData("StudentId,FullName,Department\na,,IT")]
    [InlineData("StudentId,FullName,Department\na,An")]
    public void RejectsInvalidFiles(string contents) =>
        Assert.Throws<InvalidDataException>(() => Read(contents));

    [Fact]
    public void SearchAndStableSortLeaveSourceOrderIntact()
    {
        var data = Read("StudentId,FullName,Department\nB,Anh,IT\nA,ANH,IT\nC,Zoe,BA");
        var rows = data.Search("anh");
        Assert.Equal(2, rows.Count);
        StudentCsvDataset.Sort(rows, "name");
        Assert.Equal(new[] { "B", "A" }, rows.Select(r => r.StudentId));
        StudentCsvDataset.Sort(rows, "id");
        Assert.Equal(new[] { "A", "B" }, rows.Select(r => r.StudentId));
        StudentCsvDataset.Sort(rows, "id-desc");
        Assert.Equal(new[] { "B", "A" }, rows.Select(r => r.StudentId));
        Assert.Equal(3, data.Count);
        Assert.Empty(data.Search("missing"));
        Assert.Equal("B", data.Search("")[0].StudentId);
    }
}
