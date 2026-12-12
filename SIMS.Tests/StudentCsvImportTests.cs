using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SIMS.Application.Services;
using SIMS.Domain.Entities;
using SIMS.Infrastructure.Csv;
using SIMS.Persistence.Data;
using SIMS.Persistence.Repositories;
using SIMS.Web.Services;

namespace SIMS.Tests;

public class StudentCsvImportTests : IClassFixture<SectionDatabase>
{
    private readonly SectionDatabase database;
    public StudentCsvImportTests(SectionDatabase database) => this.database = database;

    [Fact]
    public async Task ConfirmCreatesStudentWithLoginAndRoleAndPreventsDuplicateImport()
    {
        await using var db = database.Open();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<ApplicationDbContext>(db);
        services.AddIdentityCore<AppUser>().AddRoles<IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
        await using var provider = services.BuildServiceProvider();
        var users = provider.GetRequiredService<UserManager<AppUser>>();
        var roles = provider.GetRequiredService<RoleManager<IdentityRole>>();
        if (!await roles.RoleExistsAsync("Student"))
            Assert.True((await roles.CreateAsync(new IdentityRole("Student"))).Succeeded);
        var importer = new StudentCsvImportService(db, users, new StudentService(new UnitOfWork(db), users));
        var department = await db.Departments.FirstAsync();
        var row = new CsvStudent("CSV0042", "Le Minh Hieu", department.Code, "2004-02-29");
        var preview = await importer.InspectAsync(new[] { row });
        Assert.Null(Assert.Single(preview).Issue);
        var account = Assert.Single(await importer.SaveAsync(preview));
        var duplicate = Assert.Single(await importer.InspectAsync(new[] { row }));
        Assert.NotNull(duplicate.Issue);
        var user = await users.FindByEmailAsync(account.Email);
        Assert.NotNull(user);
        Assert.True(await users.IsInRoleAsync(user!, "Student"));
        Assert.True(await users.CheckPasswordAsync(user!, account.Password));
        await using var fresh = database.Open();
        var saved = await fresh.Students.SingleAsync(s => s.StudentId == row.StudentId);
        Assert.Equal(new DateTime(2004, 2, 29), saved.DateOfBirth);
        Assert.Equal(department.Id, saved.DepartmentId);
        Assert.Equal(user!.Id, saved.UserId);
    }
}
