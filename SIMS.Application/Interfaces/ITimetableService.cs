using SIMS.Domain.Entities;

namespace SIMS.Application.Interfaces;

public interface ITimetableService
{
    Task<IEnumerable<ClassSchedule>> GetAllAsync();
    Task<ClassSchedule?> GetByIdAsync(Guid id);
    Task<bool> CreateAsync(ClassSchedule schedule);
    Task<bool> UpdateAsync(ClassSchedule schedule);
    Task<bool> DeleteAsync(Guid id);
    Task<IEnumerable<Course>> GetCoursesAsync();
    Task<IEnumerable<Semester>> GetSemestersAsync();
}