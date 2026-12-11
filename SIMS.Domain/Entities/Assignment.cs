namespace SIMS.Domain.Entities;

public class Assignment : BaseEntity
{
    public Guid CourseId { get; set; }
    public Guid SemesterId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime DueDate { get; set; }
    public double MaxScore { get; set; } = 100;

    public virtual Course? Course { get; set; }
    public virtual Semester? Semester { get; set; }
    public virtual ICollection<AssignmentSubmission> Submissions { get; set; } = new List<AssignmentSubmission>();
}
