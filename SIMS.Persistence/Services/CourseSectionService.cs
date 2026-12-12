using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SIMS.Application.DTOs;
using SIMS.Application.Interfaces;
using SIMS.Domain.Entities;
using SIMS.Persistence.Data;

namespace SIMS.Persistence.Services;

public partial class CourseSectionService : ICourseSectionService
{
    private readonly ApplicationDbContext _db;
    public CourseSectionService(ApplicationDbContext db) => _db = db;

    private IQueryable<CourseSection> Query() => _db.CourseSections.AsNoTracking()
        .Where(s => !s.IsDeleted && !s.Course.IsDeleted)
        .Include(s => s.Meetings).Include(s => s.Course).Include(s => s.Semester).Include(s => s.Faculty).ThenInclude(f => f!.User);

    private static SectionDto Map(CourseSection s, int count) => new()
    {
        Id = s.Id, Code = s.Code, CourseId = s.CourseId, SemesterId = s.SemesterId,
        FacultyId = s.FacultyId, Capacity = s.Capacity, IsOpen = s.IsOpen,
        CourseCode = s.Course.Code, CourseTitle = s.Course.Title, Credits = s.Course.Credits,
        SemesterName = s.Semester.Name, SemesterActive = s.Semester.IsActive,
        FacultyName = s.Faculty?.User is { } u ? $"{u.FirstName} {u.LastName}" : "Chưa phân công",
        Meetings = s.Meetings.OrderBy(m => m.DayOfWeek).ThenBy(m => m.StartMinute).Select(m => new MeetingEditDto
        { DayOfWeek = m.DayOfWeek, StartTime = SIMS.Domain.Scheduling.ScheduleRules.Time(m.StartMinute), EndTime = SIMS.Domain.Scheduling.ScheduleRules.Time(m.EndMinute), Room = m.Room }).ToList(),
        EnrolledCount = count
    };

    public async Task<List<SectionDto>> ListAsync(string? facultyUserId = null, string? studentUserId = null)
    {
        var query = Query();
        if (facultyUserId != null) query = query.Where(s => s.Faculty != null && s.Faculty.UserId == facultyUserId);
        var mine = new List<Enrollment>();
        if (studentUserId != null)
        {
            var student = await _db.Students.SingleOrDefaultAsync(s => s.UserId == studentUserId);
            if (student == null) return new();
            mine = await _db.Enrollments.AsNoTracking().Where(e => e.StudentId == student.Id).ToListAsync();
            var mySections = mine.Select(e => e.SectionId).ToList();
            query = query.Where(s => (s.Semester.IsActive && s.IsOpen) || mySections.Contains(s.Id));
        }
        var sections = await query.OrderByDescending(s => s.Semester.StartDate).ThenBy(s => s.Code).ToListAsync();
        var ids = sections.Select(s => s.Id).ToList();
        var counts = await _db.Enrollments.Where(e => ids.Contains(e.SectionId)).GroupBy(e => e.SectionId)
            .Select(g => new { Id = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Id, x => x.Count);
        return sections.Select(s =>
        {
            var dto = Map(s, counts.GetValueOrDefault(s.Id));
            dto.IsEnrolled = mine.Any(e => e.SectionId == s.Id);
            dto.HasGrade = mine.Any(e => e.SectionId == s.Id && e.Grade.HasValue);
            dto.HasOtherSection = mine.Any(e => e.CourseId == s.CourseId && e.SemesterId == s.SemesterId && e.SectionId != s.Id);
            return dto;
        }).ToList();
    }

    public async Task<SectionDto?> GetAsync(Guid id)
    {
        var section = await Query().SingleOrDefaultAsync(s => s.Id == id);
        return section == null ? null : Map(section, await _db.Enrollments.CountAsync(e => e.SectionId == id));
    }

    public async Task<SectionOptions> OptionsAsync() => new(
        await _db.Courses.OrderBy(c => c.Code).Select(c => new SectionOption(c.Id, c.Code + " · " + c.Title)).ToListAsync(),
        await _db.Semesters.Where(s => !s.IsDeleted).OrderByDescending(s => s.StartDate).Select(s => new SectionOption(s.Id, s.Name + (s.IsActive ? " (đang hoạt động)" : ""))).ToListAsync(),
        await _db.Faculties.Include(f => f.User).OrderBy(f => f.FacultyId).Select(f => new SectionOption(f.Id, f.FacultyId + " · " + (f.User == null ? "" : f.User.FirstName + " " + f.User.LastName))).ToListAsync());

    // Serializable transactions also protect capacity against simultaneous registrations/edits.
    private async Task<SectionResult> WriteAsync(Func<Task<SectionResult>> operation)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var result = await operation();
            if (!result.Success) return result;
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return result;
        }
        catch (Exception ex) when (IsWriteConflict(ex))
        {
            return SectionResult.Fail("Dữ liệu vừa thay đổi hoặc bị trùng. Vui lòng tải lại trang và thử lại.");
        }
    }

    private static bool IsWriteConflict(Exception? error)
    {
        // EF can wrap a SQL deadlock in InvalidOperationException as well as DbUpdateException.
        for (; error != null; error = error.InnerException)
            if (error is DbUpdateConcurrencyException || error is SqlException { Number: 1205 or 2601 or 2627 }) return true;
        return false;
    }

    public Task<SectionResult> SaveAsync(SectionEditDto model, bool create) => WriteAsync(async () =>
    {
        var code = (model.Code ?? "").Trim().ToUpperInvariant();
        if (!System.Text.RegularExpressions.Regex.IsMatch(code, "^[A-Z0-9_-]{1,50}$") || model.Capacity is < 1 or > 1000)
            return SectionResult.Fail("Mã lớp hoặc sĩ số không hợp lệ.");
        if (!await _db.Courses.AnyAsync(c => c.Id == model.CourseId) ||
            !await _db.Semesters.AnyAsync(s => s.Id == model.SemesterId && !s.IsDeleted))
            return SectionResult.Fail("Vui lòng chọn môn học và học kỳ hợp lệ.");
        if (model.FacultyId.HasValue && !await _db.Faculties.AnyAsync(f => f.Id == model.FacultyId))
            return SectionResult.Fail("Giảng viên không tồn tại.");
        if (model.IsOpen && !model.FacultyId.HasValue)
            return SectionResult.Fail("Cần phân công giảng viên trước khi mở đăng ký.");
        if (await _db.CourseSections.AnyAsync(s => s.Id != model.Id && s.SemesterId == model.SemesterId && s.Code == code))
            return SectionResult.Fail("Mã lớp đã tồn tại trong học kỳ này.");
        var section = create ? new CourseSection() : await _db.CourseSections.FindAsync(model.Id);
        if (section == null || section.IsDeleted) return SectionResult.Fail("Không tìm thấy lớp học phần.");
        var enrolled = create ? 0 : await _db.Enrollments.CountAsync(e => e.SectionId == section.Id);
        // Course/semester form an immutable key; create another section to change them.
        if (!create && (section.CourseId != model.CourseId || section.SemesterId != model.SemesterId))
            return SectionResult.Fail("Không thể đổi môn hoặc học kỳ của lớp. Vui lòng tạo lớp mới.");
        if (model.Capacity < enrolled) return SectionResult.Fail($"Sĩ số tối đa không được nhỏ hơn {enrolled} sinh viên đã đăng ký.");
        if (!create && section.FacultyId != model.FacultyId)
        {
            var meetings = await _db.SectionMeetings.Where(m => m.SectionId == section.Id).ToListAsync();
            var conflict = await ScheduleConflictAsync(section.Id, section.SemesterId, model.FacultyId, meetings);
            if (conflict != null) return SectionResult.Fail(conflict);
        }
        section.Code = code;
        if (create) { section.CourseId = model.CourseId; section.SemesterId = model.SemesterId; }
        section.FacultyId = model.FacultyId;
        section.Capacity = model.Capacity;
        section.IsOpen = model.IsOpen;
        section.UpdatedAt = DateTime.UtcNow;
        if (create) _db.CourseSections.Add(section);
        return SectionResult.Ok(create ? "Đã tạo lớp học phần." : "Đã cập nhật lớp học phần.");
    });

    public Task<SectionResult> DeleteAsync(Guid id) => WriteAsync(async () =>
    {
        var section = await _db.CourseSections.FindAsync(id);
        if (section == null) return SectionResult.Fail("Không tìm thấy lớp.");
        if (await _db.Enrollments.AnyAsync(e => e.SectionId == id))
            return SectionResult.Fail("Lớp đã có sinh viên. Hãy đóng đăng ký thay vì xóa để giữ lịch sử và điểm.");
        _db.CourseSections.Remove(section);
        return SectionResult.Ok("Đã xóa lớp học phần.");
    });

    public Task<SectionResult> EnrollAsync(string userId, Guid sectionId) =>
        EnrollStudentAsync(_db.Students.Where(s => s.UserId == userId), sectionId, checkProgramme: false);

    public Task<SectionResult> AssignStudentAsync(string studentCode, Guid sectionId) =>
        EnrollStudentAsync(_db.Students.Where(s => s.StudentId == studentCode), sectionId, checkProgramme: true);

    private Task<SectionResult> EnrollStudentAsync(IQueryable<Student> students, Guid sectionId, bool checkProgramme) => WriteAsync(async () =>
    {
        var matches = await students.Take(2).ToListAsync();
        if (matches.Count > 1)
            return SectionResult.Fail("Mã sinh viên không xác định duy nhất.");
        var student = matches.SingleOrDefault();
        var section = await Query().SingleOrDefaultAsync(s => s.Id == sectionId);
        if (student == null || section == null) return SectionResult.Fail("Không tìm thấy sinh viên hoặc lớp học phần.");
        // In this SIMS model each department represents one academic programme.
        if (checkProgramme && (student.DepartmentId == Guid.Empty || student.DepartmentId != section.Course.DepartmentId))
            return SectionResult.Fail("Không thể phân lớp: sinh viên và môn học khác chương trình đào tạo (khoa).");
        if (!section.IsOpen || !section.Semester.IsActive || section.Semester.IsDeleted || section.Faculty == null)
            return SectionResult.Fail("Lớp chưa mở đăng ký hoặc học kỳ không còn hoạt động.");
        if (await _db.Enrollments.AnyAsync(e => e.StudentId == student.Id && e.CourseId == section.CourseId && e.SemesterId == section.SemesterId))
            return SectionResult.Fail("Bạn đã đăng ký một lớp của môn này trong cùng học kỳ.");
        if (await _db.Enrollments.CountAsync(e => e.SectionId == sectionId) >= section.Capacity)
            return SectionResult.Fail("Lớp đã đủ sĩ số. Vui lòng chọn lớp khác.");
        var scheduleConflict = await StudentScheduleConflictAsync(student.Id, section);
        if (scheduleConflict != null) return SectionResult.Fail(scheduleConflict);
        _db.Enrollments.Add(new Enrollment { StudentId = student.Id, SectionId = section.Id, CourseId = section.CourseId, SemesterId = section.SemesterId, EnrollmentDate = DateTime.UtcNow });
        return SectionResult.Ok("Đăng ký lớp học phần thành công.");
    });

    public Task<SectionResult> DropAsync(string userId, Guid sectionId) => WriteAsync(async () =>
    {
        var enrollment = await _db.Enrollments.Include(e => e.Section).ThenInclude(s => s.Semester)
            .SingleOrDefaultAsync(e => e.SectionId == sectionId && e.Student != null && e.Student.UserId == userId);
        if (enrollment == null) return SectionResult.Fail("Không tìm thấy đăng ký của bạn.");
        if (enrollment.Grade.HasValue) return SectionResult.Fail("Không thể hủy lớp đã có điểm.");
        if (!enrollment.Section.Semester.IsActive || !enrollment.Section.IsOpen)
            return SectionResult.Fail("Lớp đã đóng đăng ký hoặc học kỳ đã kết thúc.");
        _db.Enrollments.Remove(enrollment);
        return SectionResult.Ok("Đã hủy đăng ký lớp học phần.");
    });

    public Task<bool> CanTeachAsync(Guid sectionId, string userId, bool administrator) =>
        _db.CourseSections.AnyAsync(s => s.Id == sectionId && !s.IsDeleted && !s.Course.IsDeleted &&
            (administrator || (s.Faculty != null && s.Faculty.UserId == userId)));

    public Task<List<CourseGradeDto>> GradesAsync(Guid sectionId) => _db.Enrollments.AsNoTracking()
        .Where(e => e.SectionId == sectionId && e.Student != null).OrderBy(e => e.Student!.StudentId)
        .Select(e => new CourseGradeDto { EnrollmentId = e.Id, StudentId = e.StudentId, StudentCode = e.Student!.StudentId,
            StudentName = e.Student.User == null ? e.Student.StudentId : e.Student.User.FirstName + " " + e.Student.User.LastName, Grade = e.Grade }).ToListAsync();

    public Task<SectionResult> SaveGradesAsync(Guid sectionId, string userId, bool administrator, List<CourseGradeUpdateDto> updates) => WriteAsync(async () =>
    {
        if (!await CanTeachAsync(sectionId, userId, administrator)) return SectionResult.Fail("Bạn không được phân công lớp này.");
        if (updates.Any(u => u.Grade.HasValue && (!double.IsFinite(u.Grade.Value) || u.Grade < 0 || u.Grade > 10)) ||
            updates.Select(u => u.EnrollmentId).Distinct().Count() != updates.Count)
            return SectionResult.Fail("Điểm phải từ 0 đến 10 và mỗi sinh viên chỉ xuất hiện một lần.");
        var ids = updates.Select(u => u.EnrollmentId).ToList();
        var enrollments = await _db.Enrollments.Where(e => e.SectionId == sectionId && ids.Contains(e.Id)).ToListAsync();
        if (enrollments.Count != updates.Count) return SectionResult.Fail("Danh sách sinh viên không thuộc lớp này hoặc vừa thay đổi. Vui lòng tải lại.");
        foreach (var enrollment in enrollments) enrollment.Grade = updates.Single(u => u.EnrollmentId == enrollment.Id).Grade;
        return SectionResult.Ok("Đã lưu điểm của lớp học phần.");
    });
}
