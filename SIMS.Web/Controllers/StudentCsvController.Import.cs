using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SIMS.Web.Services;

namespace SIMS.Web.Controllers;

public partial class StudentCsvController
{
    private const int ImportPageSize = 25;
    private Upload? FindUpload(string key) =>
        cache.TryGetValue<Upload>(CacheKey, out var item) && item?.Key == key ? item : null;

    private IActionResult Expired()
    {
        ModelState.AddModelError("", "Phiên CSV đã hết hạn hoặc tệp đã thay đổi. Hãy nạp lại tệp.");
        return View("Index");
    }

    private static bool Ready(ImportStudent s) => s.Issue is null && s.Birth.HasValue;
    private static string Signature(IEnumerable<ImportStudent> rows) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", rows.Where(Ready)
            .Select(r => r.Row.StudentId + "|" + r.DepartmentId)))));

    private static ImportPreview Preview(string key, string? q, int page, List<ImportStudent> rows)
    {
        int pages = Math.Max(1, (rows.Count + ImportPageSize - 1) / ImportPageSize);
        page = Math.Clamp(page, 1, pages);
        return new(key, q ?? "", page, pages, rows.Count, rows.Count(Ready),
            rows.Skip((page - 1) * ImportPageSize).Take(ImportPageSize).ToList(), Signature(rows));
    }

    [HttpGet]
    public async Task<IActionResult> PreviewImport(string key, string? q, int page,
        [FromServices] StudentCsvImportService importer)
    {
        var upload = FindUpload(key);
        if (upload is null) return Expired();
        var rows = await importer.InspectAsync(upload.Data.Search(q));
        return View("Import", Preview(key, q, page, rows));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmImport(string key, string? q, int page, string scope,
        string? signature, int[]? selected, Dictionary<int, string?>? births,
        [FromServices] StudentCsvImportService importer, [FromServices] ILogger<StudentCsvController> logger)
    {
        var upload = FindUpload(key);
        if (upload is null) return Expired();
        var rows = await importer.InspectAsync(upload.Data.Search(q));
        var preview = Preview(key, q, page, rows);
        var batch = new List<ImportStudent>();
        if (scope == "all")
        {
            if (signature != preview.ReadySignature)
                ModelState.AddModelError("", "Danh sách có thay đổi. Kiểm tra lại trước khi lưu.");
            else batch.AddRange(rows.Where(Ready));
        }
        else if (scope == "page")
        {
            foreach (int index in (selected ?? Array.Empty<int>()).Distinct())
            {
                if (index < 0 || index >= preview.Rows.Count) return BadRequest();
                var student = preview.Rows[index];
                var birth = births != null && births.TryGetValue(index, out var date) ? StudentCsvImportService.ParseBirth(date) : student.Birth;
                if (student.Issue is not null || birth is null)
                    ModelState.AddModelError("", $"{student.Row.StudentId}: {student.Issue ?? "Cần ngày sinh hợp lệ."}");
                else batch.Add(student with { Birth = birth });
            }
        }
        else return BadRequest();
        if (batch.Count == 0 && ModelState.IsValid) ModelState.AddModelError("", "Chưa chọn dòng hợp lệ để lưu.");
        if (!ModelState.IsValid) return View("Import", preview);
        try
        {
            var accounts = await importer.SaveAsync(batch);
            return View("Imported", accounts);
        }
        catch (InvalidDataException ex) { ModelState.AddModelError("", ex.Message); }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "Student CSV import rolled back.");
            ModelState.AddModelError("", "Dữ liệu đã thay đổi hoặc SQL Server từ chối ghi. Hãy xem lại trước khi thử lại.");
        }
        return View("Import", Preview(key, q, page, await importer.InspectAsync(upload.Data.Search(q))));
    }
}
