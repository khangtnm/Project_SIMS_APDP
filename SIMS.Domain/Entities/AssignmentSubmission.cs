namespace SIMS.Domain.Entities;

public class AssignmentSubmission : BaseEntity
{
    public Guid AssignmentId { get; set; }
    public Guid StudentId { get; set; }
    public string SubmissionText { get; set; } = string.Empty;
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
    public double? Score { get; set; }
    public string Feedback { get; set; } = string.Empty;

    public virtual Assignment? Assignment { get; set; }
    public virtual Student? Student { get; set; }
}
