# Feature Implementation Notes

## Timetable Management
- Faculty and Administrator can create, edit and delete class schedules.
- Faculty access is limited to courses assigned to their faculty profile.
- Students can only view schedules matching their own course and semester enrolments.
- Schedule validation checks the day, room, time range, semester and overlapping times for the same course.

## Assignment Management
- Faculty and Administrator can create assignments.
- Faculty access is limited to assigned courses.
- Students only see assignments for courses and semesters in which they are enrolled.
- Students can submit or update a text submission before the deadline.
- Faculty and Administrator can review submissions, enter a score within the assignment maximum and provide feedback.
- Students can view their submission results and feedback.

## Academic Transcript
- The transcript reads course grades from `Enrollment.Grade`, the existing grade source.
- It shows course results by semester, earned credits and a credit-weighted cumulative average (CPA).
- When an `AcademicRecord` exists, its stored GPA, CPA and academic status are displayed; otherwise CPA is calculated from existing graded enrolments and GPA remains unavailable until an academic record is stored.
- The implementation does not create a second grade table or duplicate course-grade values.

## Testing
- `SIMS.Tests` contains xUnit tests for TimetableService create, update and delete behavior using Moq and FluentAssertions.
- Run the suite with `dotnet test SIMS.sln`.

## Version Control
- `.gitignore` excludes IDE caches, build output and test results.
- The repository is initialized with Git; use `git status`, `git add`, `git commit` and `git log` to track changes.
