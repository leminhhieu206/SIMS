using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SIMS.Application.DTOs;
using SIMS.Application.Interfaces;
using SIMS.Domain.Entities;
using SIMS.Domain.Factories;
using SIMS.Infrastructure.Csv;
using SIMS.Persistence.Data;

namespace SIMS.Web.Services;

public sealed record ImportStudent(CsvStudent Row, Guid DepartmentId, string First, string Last,
    DateTime? Birth, string? Issue);
public sealed record ImportedAccount(string StudentId, string Email, string Password);
public sealed record ImportPreview(string Key, string Query, int Page, int Pages, int Total, int Ready,
    IReadOnlyList<ImportStudent> Rows, string ReadySignature);

public class StudentCsvImportService(ApplicationDbContext db, UserManager<AppUser> users, IStudentService students)
{
    private readonly UserFactory studentFactory = new StudentFactory();

    public async Task<List<ImportStudent>> InspectAsync(IEnumerable<CsvStudent> rows)
    {
        var ids = (await db.Students.IgnoreQueryFilters().Select(s => s.StudentId).ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var emails = (await db.Users.Select(u => new { u.Email, u.UserName }).ToListAsync())
            .SelectMany(u => new[] { u.Email, u.UserName }).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var departments = (await db.Departments.Select(d => new { d.Name, d.Code, d.Id }).ToListAsync())
            .SelectMany(d => new[] { (d.Name, d.Id), (d.Code, d.Id) })
            .ToLookup(d => d.Item1, d => d.Id, StringComparer.OrdinalIgnoreCase);
        return rows.Select(row =>
        {
            var matches = departments[row.Department].Distinct().ToArray();
            var parts = row.FullName.Split(' ', 2, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            var email = StudentFactory.EmailFor(row.StudentId);
            string? issue = null;
            if (ids.Contains(row.StudentId) || emails.Contains(email)) issue = "Đã có mã sinh viên hoặc tài khoản";
            else if (matches.Length != 1) issue = "Khoa chưa khớp";
            else if (parts.Length != 2) issue = "Cần đủ họ và tên";
            else if (email.Length > 256 || !row.StudentId.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-'))
                issue = "Mã sinh viên không hợp lệ";
            return new ImportStudent(row, matches.FirstOrDefault(), parts.FirstOrDefault() ?? "",
                parts.LastOrDefault() ?? "", ParseBirth(row.DateOfBirth), issue);
        }).ToList();
    }

    public static DateTime? ParseBirth(string? value) =>
        DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
        && date > DateTime.MinValue && date <= DateTime.Today ? date : null;

    public async Task<List<ImportedAccount>> SaveAsync(List<ImportStudent> selected)
    {
        var accounts = new List<ImportedAccount>();
        await using var tx = await db.Database.BeginTransactionAsync();
        foreach (var s in selected)
        {
            var user = studentFactory.CreateUser(s.Row.StudentId, s.First, s.Last);
            string email = user.Email!;
            string password = Convert.ToHexString(RandomNumberGenerator.GetBytes(12)) + "aA1!";
            var result = await users.CreateAsync(user, password);
            if (result.Succeeded) result = await users.AddToRoleAsync(user, studentFactory.Role);
            if (!result.Succeeded)
                throw new InvalidDataException($"Không thể tạo tài khoản {s.Row.StudentId}: " +
                    string.Join(" ", result.Errors.Select(e => e.Description)));
            if (!await students.CreateStudentAsync(new CreateStudentDto { UserId = user.Id, StudentId = s.Row.StudentId,
                FirstName = s.First, LastName = s.Last, DepartmentId = s.DepartmentId, DateOfBirth = s.Birth!.Value }))
                throw new InvalidDataException($"Không thể lưu sinh viên {s.Row.StudentId}.");
            accounts.Add(new(s.Row.StudentId, email, password));
            db.ChangeTracker.Clear();
        }
        await tx.CommitAsync();
        return accounts;
    }
}
