using SIMS.Application.DTOs;
using SIMS.Application.Interfaces;
using SIMS.Domain.Entities;
using SIMS.Domain.Interfaces;

namespace SIMS.Application.Services;

public class StudentService : IStudentService
{
    private readonly IUnitOfWork _unitOfWork;

    public StudentService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<IEnumerable<StudentDto>> GetAllStudentsAsync()
    {
        var students = await _unitOfWork.Repository<Student>().GetAllAsync();
        var depts = await _unitOfWork.Repository<Department>().GetAllAsync();
        
        return students.Select(s => new StudentDto
        {
            Id = s.Id,
            UserId = s.UserId,
            StudentId = s.StudentId,
            DateOfBirth = s.DateOfBirth,
            Address = s.Address,
            DepartmentId = s.DepartmentId,
            DepartmentName = depts.FirstOrDefault(d => d.Id == s.DepartmentId)?.Name ?? "N/A"
        });
    }

    public async Task<StudentDto?> GetStudentByIdAsync(Guid id)
    {
        var student = await _unitOfWork.Repository<Student>().GetByIdAsync(id);
        if (student == null) return null;

        return new StudentDto
        {
            Id = student.Id,
            UserId = student.UserId,
            StudentId = student.StudentId,
            DateOfBirth = student.DateOfBirth,
            Address = student.Address,
            DepartmentId = student.DepartmentId
        };
    }

    public async Task<bool> CreateStudentAsync(CreateStudentDto dto)
    {
        var student = new Student
        {
            UserId = dto.UserId,
            StudentId = dto.StudentId,
            DateOfBirth = dto.DateOfBirth,
            Address = dto.Address,
            DepartmentId = dto.DepartmentId,
            EnrollmentDate = DateTime.UtcNow
        };

        await _unitOfWork.Repository<Student>().AddAsync(student);
        var result = await _unitOfWork.CompleteAsync();
        return result > 0;
    }

    public async Task<bool> UpdateStudentAsync(UpdateStudentDto dto)
    {
        var student = await _unitOfWork.Repository<Student>().GetByIdAsync(dto.Id);
        if (student == null) return false;

        student.DateOfBirth = dto.DateOfBirth;
        student.Address = dto.Address;
        student.DepartmentId = dto.DepartmentId;

        _unitOfWork.Repository<Student>().Update(student);
        await _unitOfWork.CompleteAsync();
        return true;
    }

    public async Task<bool> DeleteStudentAsync(Guid id)
    {
        var student = await _unitOfWork.Repository<Student>().GetByIdAsync(id);
        if (student == null) return false;

        // Remove restrictive dependent records before deleting the student.
        var enrollments = await _unitOfWork.Repository<Enrollment>().FindAsync(e => e.StudentId == id);
        var submissions = await _unitOfWork.Repository<AssignmentSubmission>().FindAsync(s => s.StudentId == id);
        var academicRecords = await _unitOfWork.Repository<AcademicRecord>().FindAsync(r => r.StudentId == id);
        _unitOfWork.Repository<Enrollment>().RemoveRange(enrollments);
        _unitOfWork.Repository<AssignmentSubmission>().RemoveRange(submissions);
        _unitOfWork.Repository<AcademicRecord>().RemoveRange(academicRecords);
        _unitOfWork.Repository<Student>().Remove(student);
        var result = await _unitOfWork.CompleteAsync();
        return result > 0;
    }

    public async Task<IEnumerable<Department>> GetDepartmentsAsync()
    {
        return await _unitOfWork.Repository<Department>().GetAllAsync();
    }
}
