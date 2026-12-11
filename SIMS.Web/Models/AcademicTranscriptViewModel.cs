using SIMS.Application.DTOs;
using SIMS.Domain.Entities;

namespace SIMS.Web.Models;

public class AcademicTranscriptViewModel
{
    public IEnumerable<MyGradeDto> Grades { get; set; } = Enumerable.Empty<MyGradeDto>();
    public IEnumerable<AcademicRecord> AcademicRecords { get; set; } = Enumerable.Empty<AcademicRecord>();
    public double? GPA { get; set; }
    public double? CPA { get; set; }
    public string AcademicStatus { get; set; } = "Not available";
    public bool UsesStoredAcademicRecord { get; set; }
}
