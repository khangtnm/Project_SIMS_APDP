using FluentAssertions;
using Moq;
using SIMS.Application.Services;
using SIMS.Domain.Entities;
using SIMS.Domain.Interfaces;

namespace SIMS.Tests;

public class TimetableServiceTests
{
    [Fact]
    public async Task CreateAsync_WhenRepositorySavesSchedule_ReturnsTrue()
    {
        var repository = new Mock<IGenericRepository<ClassSchedule>>();
        var unitOfWork = new Mock<IUnitOfWork>();
        var schedule = CreateSchedule();
        unitOfWork.Setup(x => x.Repository<ClassSchedule>()).Returns(repository.Object);
        repository.Setup(x => x.AddAsync(schedule)).Returns(Task.CompletedTask);
        unitOfWork.Setup(x => x.CompleteAsync()).ReturnsAsync(1);

        var result = await new TimetableService(unitOfWork.Object).CreateAsync(schedule);

        result.Should().BeTrue();
        repository.Verify(x => x.AddAsync(schedule), Times.Once);
        unitOfWork.Verify(x => x.CompleteAsync(), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_WhenNoRecordsAreSaved_ReturnsFalse()
    {
        var repository = new Mock<IGenericRepository<ClassSchedule>>();
        var unitOfWork = new Mock<IUnitOfWork>();
        var schedule = CreateSchedule();
        unitOfWork.Setup(x => x.Repository<ClassSchedule>()).Returns(repository.Object);
        repository.Setup(x => x.AddAsync(schedule)).Returns(Task.CompletedTask);
        unitOfWork.Setup(x => x.CompleteAsync()).ReturnsAsync(0);

        var result = await new TimetableService(unitOfWork.Object).CreateAsync(schedule);

        result.Should().BeFalse();
    }

    [Fact]
    public async Task UpdateAsync_WhenScheduleExists_UpdatesAndReturnsTrue()
    {
        var repository = new Mock<IGenericRepository<ClassSchedule>>();
        var unitOfWork = new Mock<IUnitOfWork>();
        var existing = CreateSchedule();
        var updated = new ClassSchedule { Id = existing.Id, CourseId = Guid.NewGuid(), SemesterId = Guid.NewGuid(), DayOfWeek = 4, StartTime = new TimeSpan(13, 0, 0), EndTime = new TimeSpan(15, 0, 0), Room = "B202" };
        unitOfWork.Setup(x => x.Repository<ClassSchedule>()).Returns(repository.Object);
        repository.Setup(x => x.GetByIdAsync(existing.Id)).ReturnsAsync(existing);
        unitOfWork.Setup(x => x.CompleteAsync()).ReturnsAsync(1);

        var result = await new TimetableService(unitOfWork.Object).UpdateAsync(updated);

        result.Should().BeTrue();
        existing.Room.Should().Be("B202");
        repository.Verify(x => x.Update(existing), Times.Once);
    }

    [Fact]
    public async Task DeleteAsync_WhenScheduleDoesNotExist_ReturnsFalse()
    {
        var repository = new Mock<IGenericRepository<ClassSchedule>>();
        var unitOfWork = new Mock<IUnitOfWork>();
        var id = Guid.NewGuid();
        unitOfWork.Setup(x => x.Repository<ClassSchedule>()).Returns(repository.Object);
        repository.Setup(x => x.GetByIdAsync(id)).ReturnsAsync((ClassSchedule?)null);

        var result = await new TimetableService(unitOfWork.Object).DeleteAsync(id);

        result.Should().BeFalse();
        repository.Verify(x => x.Remove(It.IsAny<ClassSchedule>()), Times.Never);
    }

    private static ClassSchedule CreateSchedule() => new()
    {
        CourseId = Guid.NewGuid(),
        SemesterId = Guid.NewGuid(),
        DayOfWeek = 1,
        StartTime = new TimeSpan(9, 0, 0),
        EndTime = new TimeSpan(11, 0, 0),
        Room = "A101"
    };
}
