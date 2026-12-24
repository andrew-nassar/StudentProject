using StudentProject.Domain.Entities;

namespace StudentProject.Domain.Interfaces;

public interface IStudentRepository
{
    Task<Student?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Student?> GetByUsernameNormalizedAsync(string usernameNormalized, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<Student> Items, int TotalCount)> GetPagedByTeacherAsync(Guid teacherId, string? gradeName, string? search, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Student>> GetByTeacherAndGradeAsync(Guid teacherId, string gradeName, CancellationToken cancellationToken = default);
    Task<bool> UsernameExistsAsync(string usernameNormalized, CancellationToken cancellationToken = default);
    Task AddAsync(Student student, CancellationToken cancellationToken = default);
    Task UpdateAsync(Student student, CancellationToken cancellationToken = default);
    Task UpdateManyAsync(IReadOnlyList<Student> students, CancellationToken cancellationToken = default);
    Task DeleteAsync(Student student, CancellationToken cancellationToken = default);
}
