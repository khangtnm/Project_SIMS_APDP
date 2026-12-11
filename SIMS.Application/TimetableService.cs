using SIMS.Application.Interfaces;
using SIMS.Domain.Entities;
using SIMS.Domain.Interfaces;

namespace SIMS.Application.Services;

public class TimetableService : ITimetableService
{
    private readonly IUnitOfWork _unitOfWork;

    public TimetableService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<IEnumerable<ClassSchedule>> GetAllAsync()
    {
        return await _unitOfWork.Repository<ClassSchedule>().GetAllAsync();
    }

    public async Task<ClassSchedule?> GetByIdAsync(Guid id)
    {
        return await _unitOfWork.Repository<ClassSchedule>().GetByIdAsync(id);
    }

    public async Task<bool> CreateAsync(ClassSchedule schedule)
    {
        await _unitOfWork.Repository<ClassSchedule>().AddAsync(schedule);
        return await _unitOfWork.CompleteAsync() > 0;
    }

    public async Task<bool> UpdateAsync(ClassSchedule schedule)
    {
        var existing = await GetByIdAsync(schedule.Id);
        if (existing == null) return false;

        existing.CourseId = schedule.CourseId;
        existing.SemesterId = schedule.SemesterId;
        existing.DayOfWeek = schedule.DayOfWeek;
        existing.StartTime = schedule.StartTime;
        existing.EndTime = schedule.EndTime;
        existing.Room = schedule.Room;

        _unitOfWork.Repository<ClassSchedule>().Update(existing);
        return await _unitOfWork.CompleteAsync() > 0;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var schedule = await GetByIdAsync(id);
        if (schedule == null) return false;

        _unitOfWork.Repository<ClassSchedule>().Remove(schedule);
        return await _unitOfWork.CompleteAsync() > 0;
    }

    public async Task<IEnumerable<Course>> GetCoursesAsync()
    {
        return await _unitOfWork.Repository<Course>().GetAllAsync();
    }

    public async Task<IEnumerable<Semester>> GetSemestersAsync()
    {
        return await _unitOfWork.Repository<Semester>().GetAllAsync();
    }
}