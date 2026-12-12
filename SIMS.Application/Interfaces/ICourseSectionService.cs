using SIMS.Application.DTOs;
namespace SIMS.Application.Interfaces;

public interface ICourseSectionService
{
    Task<SectionResult> SaveScheduleAsync(SectionScheduleDto model);
    Task<TimetableDto> TimetableAsync(DateTime week, string userId, string role);
    Task<List<SectionDto>> ListAsync(string? facultyUserId = null, string? studentUserId = null);
    Task<SectionDto?> GetAsync(Guid id);
    Task<SectionOptions> OptionsAsync();
    Task<SectionResult> SaveAsync(SectionEditDto model, bool create);
    Task<SectionResult> DeleteAsync(Guid id);
    Task<SectionResult> EnrollAsync(string userId, Guid sectionId);
    Task<SectionResult> AssignStudentAsync(string studentCode, Guid sectionId);
    Task<SectionResult> DropAsync(string userId, Guid sectionId);
    Task<bool> CanTeachAsync(Guid sectionId, string userId, bool administrator);
    Task<List<CourseGradeDto>> GradesAsync(Guid sectionId);
    Task<SectionResult> SaveGradesAsync(Guid sectionId, string userId, bool administrator, List<CourseGradeUpdateDto> updates);
}
