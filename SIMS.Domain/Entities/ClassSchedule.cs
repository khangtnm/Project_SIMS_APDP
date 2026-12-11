using SIMS.Domain.Entities;

namespace SIMS.Domain.Entities;

public class ClassSchedule : BaseEntity
{
    public Guid CourseId { get; set; }
    public Guid SemesterId { get; set; }
    public int DayOfWeek { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public string Room { get; set; } = string.Empty;

    public virtual Course? Course { get; set; }
    public virtual Semester? Semester { get; set; }
}
