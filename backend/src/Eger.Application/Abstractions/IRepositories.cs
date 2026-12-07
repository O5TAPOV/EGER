using Eger.Domain.Entities;

namespace Eger.Application.Abstractions;

public interface IUserRepository
{
    Task<User?> GetByIdAsync(string id, CancellationToken ct = default);
    Task<User?> GetByEmailAsync(string email, CancellationToken ct = default);
    Task<IReadOnlyList<User>> GetByIdsAsync(IEnumerable<string> ids, CancellationToken ct = default);
    Task CreateAsync(User user, CancellationToken ct = default);
    Task UpdateAsync(User user, CancellationToken ct = default);
    Task DeleteAsync(string id, CancellationToken ct = default);
    Task<bool> EmailExistsAsync(string email, string? exceptUserId = null, CancellationToken ct = default);
    Task EnsureIndexesAsync(CancellationToken ct = default);
}

public interface IStudentRepository
{
    Task<Student?> GetByIdAsync(string id, CancellationToken ct = default);
    Task<Student?> GetByUserIdAsync(string userId, CancellationToken ct = default);
    Task<IReadOnlyList<Student>> GetAllAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Student>> GetByGroupAsync(string group, CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetGroupsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Student>> GetByIdsAsync(IEnumerable<string> ids, CancellationToken ct = default);
    Task<bool> CardExistsAsync(string card, string? exceptId = null, CancellationToken ct = default);
    Task CreateAsync(Student student, CancellationToken ct = default);
    Task UpdateAsync(Student student, CancellationToken ct = default);
    Task DeleteAsync(string id, CancellationToken ct = default);
    Task<long> CountAsync(CancellationToken ct = default);
    Task EnsureIndexesAsync(CancellationToken ct = default);
}

public interface IProfessorRepository
{
    Task<Professor?> GetByIdAsync(string id, CancellationToken ct = default);
    Task<Professor?> GetByUserIdAsync(string userId, CancellationToken ct = default);
    Task<IReadOnlyList<Professor>> GetAllAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Professor>> GetByIdsAsync(IEnumerable<string> ids, CancellationToken ct = default);
    Task CreateAsync(Professor professor, CancellationToken ct = default);
    Task UpdateAsync(Professor professor, CancellationToken ct = default);
    Task DeleteAsync(string id, CancellationToken ct = default);
    Task<long> CountAsync(CancellationToken ct = default);
    Task EnsureIndexesAsync(CancellationToken ct = default);
}

public interface ISubjectRepository
{
    Task<Subject?> GetByIdAsync(string id, CancellationToken ct = default);
    Task<IReadOnlyList<Subject>> GetAllAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Subject>> GetByProfessorAsync(string professorId, CancellationToken ct = default);
    Task<bool> AnyWithProfessorAsync(string professorId, CancellationToken ct = default);
    Task CreateAsync(Subject subject, CancellationToken ct = default);
    Task UpdateAsync(Subject subject, CancellationToken ct = default);
    Task DeleteAsync(string id, CancellationToken ct = default);
    Task<long> CountAsync(CancellationToken ct = default);
    Task EnsureIndexesAsync(CancellationToken ct = default);
}

public interface IGradeRepository
{
    Task<Grade?> GetByIdAsync(string id, CancellationToken ct = default);
    Task<IReadOnlyList<Grade>> GetAllAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Grade>> GetByStudentAsync(string studentId, CancellationToken ct = default);
    Task<IReadOnlyList<Grade>> GetBySubjectAsync(string subjectId, CancellationToken ct = default);
    Task<IReadOnlyList<Grade>> GetByStudentSubjectAsync(string studentId, string subjectId, CancellationToken ct = default);
    Task<IReadOnlyList<Grade>> GetBySubjectForStudentsAsync(string subjectId, IEnumerable<string> studentIds, CancellationToken ct = default);
    Task<IReadOnlyList<Grade>> GetBySubjectsAsync(IEnumerable<string> subjectIds, CancellationToken ct = default);
    Task<IReadOnlyList<Grade>> GetByStudentsAsync(IEnumerable<string> studentIds, CancellationToken ct = default);
    Task<IReadOnlyList<Grade>> GetBySessionAsync(string sessionId, CancellationToken ct = default);
    Task SetDateForSessionAsync(string sessionId, DateTime date, CancellationToken ct = default);
    Task<bool> AnyBySubjectAsync(string subjectId, CancellationToken ct = default);
    Task<bool> AnyByProfessorAsync(string professorId, CancellationToken ct = default);
    Task CreateAsync(Grade grade, CancellationToken ct = default);
    Task UpdateAsync(Grade grade, CancellationToken ct = default);
    Task DeleteAsync(string id, CancellationToken ct = default);
    Task DeleteByStudentAsync(string studentId, CancellationToken ct = default);
    Task DeleteBySessionAsync(string sessionId, CancellationToken ct = default);
    Task DeleteAllAsync(CancellationToken ct = default);
    Task<long> CountAsync(CancellationToken ct = default);
    Task EnsureIndexesAsync(CancellationToken ct = default);
}

public interface IClassSessionRepository
{
    Task<ClassSession?> GetByIdAsync(string id, CancellationToken ct = default);
    Task<IReadOnlyList<ClassSession>> GetBySubjectGroupAsync(string subjectId, string group, CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetGroupsBySubjectAsync(string subjectId, CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetSubjectIdsByGroupAsync(string group, CancellationToken ct = default);
    Task<IReadOnlyList<ClassSession>> GetByGroupAsync(string group, CancellationToken ct = default);
    Task CreateAsync(ClassSession session, CancellationToken ct = default);
    Task UpdateAsync(ClassSession session, CancellationToken ct = default);
    Task DeleteAsync(string id, CancellationToken ct = default);
    Task DeleteAllAsync(CancellationToken ct = default);
    Task EnsureIndexesAsync(CancellationToken ct = default);
}

public interface IJournalSheetRepository
{
    Task<JournalSheet?> GetBySubjectGroupAsync(string subjectId, string group, CancellationToken ct = default);
    Task<IReadOnlyList<JournalSheet>> GetByGroupAsync(string group, CancellationToken ct = default);
    Task CreateAsync(JournalSheet sheet, CancellationToken ct = default);
    Task UpdateAsync(JournalSheet sheet, CancellationToken ct = default);
    Task DeleteAsync(string id, CancellationToken ct = default);
    Task DeleteAllAsync(CancellationToken ct = default);
    Task EnsureIndexesAsync(CancellationToken ct = default);
}

public interface IGradingSettingsRepository
{
    Task<Eger.Domain.Entities.GradingSettings> GetAsync(CancellationToken ct = default);
    Task UpdateAsync(Eger.Domain.Entities.GradingSettings settings, CancellationToken ct = default);
}
