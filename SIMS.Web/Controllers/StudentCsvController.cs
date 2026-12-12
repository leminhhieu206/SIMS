using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using SIMS.Infrastructure.Csv;

namespace SIMS.Web.Controllers;

public sealed record StudentCsvPage(string Key, string FileName, int Total, int Matches,
    double LoadMs, double SearchMs, double SortMs, string Query, string Order, int Page,
    int PageCount, IReadOnlyList<CsvStudent> Rows);

[Authorize(Roles = "Administrator")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public partial class StudentCsvController(IMemoryCache cache, IWebHostEnvironment env) : Controller
{
    private sealed record Upload(string Key, string Name, IStudentCsvRepository Data, double LoadMs);
    private string CacheKey => "student-csv:" + (User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("Missing user ID."));

    [HttpGet]
    public IActionResult Index(string? key, string? q, string order = "original", int page = 1)
    {
        if (string.IsNullOrEmpty(key)) return View();
        if (!cache.TryGetValue<Upload>(CacheKey, out var upload) || upload is null || upload.Key != key)
        {
            ModelState.AddModelError("", "Phiên CSV đã hết hạn hoặc đã được thay bằng tệp khác. Hãy nạp lại.");
            return View();
        }
        var timer = Stopwatch.StartNew();
        var matches = upload.Data.Search(q);
        double searchMs = timer.Elapsed.TotalMilliseconds;
        timer.Restart();
        StudentCsvDataset.Sort(matches, order);
        double sortMs = timer.Elapsed.TotalMilliseconds;
        const int pageSize = 25;
        int pages = Math.Max(1, (matches.Count + pageSize - 1) / pageSize);
        page = Math.Clamp(page, 1, pages);
        return View(new StudentCsvPage(key, upload.Name, upload.Data.Count, matches.Count, upload.LoadMs,
            searchMs, sortMs, q ?? "", order, page, pages, matches.Skip((page - 1) * pageSize).Take(pageSize).ToList()));
    }

    // Export the full filtered/sorted CSV snapshot, not just the current page.
    [HttpGet]
    public IActionResult Export(string key, string? q, string order = "original")
    {
        var upload = FindUpload(key);
        if (upload is null) return Expired();
        var matches = upload.Data.Search(q);
        StudentCsvDataset.Sort(matches, order);
        return File(StudentCsvFileWriter.Write(matches), "text/csv; charset=utf-8", "Students-filtered.csv");
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(6 * 1024 * 1024)]
    public IActionResult Load(IFormFile? file, bool sample = false)
    {
        if (!sample && (file is null || file.Length is 0 or > 5242880 ||
            !string.Equals(Path.GetExtension(file.FileName), ".csv", StringComparison.OrdinalIgnoreCase)))
        {
            ModelState.AddModelError("", "Chọn một tệp .csv có dữ liệu, tối đa 5 MB.");
            return View("Index");
        }
        const string sampleName = "Students-demo.csv";
        using var stream = sample ? System.IO.File.OpenRead(Path.Combine(env.WebRootPath, "samples", sampleName))
            : file!.OpenReadStream();
        try
        {
            var timer = Stopwatch.StartNew();
            IStudentCsvRepository data = new CachingStudentRepository(CsvStudentRepository.Read(stream));
            double loadMs = timer.Elapsed.TotalMilliseconds;
            var upload = new Upload(Guid.NewGuid().ToString("N"), sample ? sampleName : Path.GetFileName(file!.FileName),
                data, loadMs);
            cache.Set(CacheKey, upload, TimeSpan.FromMinutes(20));
            return RedirectToAction(nameof(Index), new { key = upload.Key });
        }
        catch (InvalidDataException ex)
        {
            ModelState.AddModelError("", ex.Message);
            return View("Index");
        }
    }
}
