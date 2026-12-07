using Eger.Application.Abstractions;
using Eger.Domain.Entities;

namespace Eger.Infrastructure.Mongo;

// Обгортка над GradeRepository: кожна зміна балу потрапляє в журнал змін,
// хоч би з якого сервісу її зробили. Читання проходять без змін.
public class AuditingGradeRepository : IGradeRepository
{
    private readonly IGradeRepository _inner;
    private readonly IGradeAuditRepository _audit;
    private readonly IAuditContext _context;

    public AuditingGradeRepository(IGradeRepository inner, IGradeAuditRepository audit, IAuditContext context)
    {
        _inner = inner;
        _audit = audit;
        _context = context;
    }

    public Task<Grade?> GetByIdAsync(string id, CancellationToken ct = default) => _inner.GetByIdAsync(id, ct);
    public Task<IReadOnlyList<Grade>> GetAllAsync(CancellationToken ct = default) => _inner.GetAllAsync(ct);
    public Task<IReadOnlyList<Grade>> GetByStudentAsync(string studentId, CancellationToken ct = default) => _inner.GetByStudentAsync(studentId, ct);
    public Task<IReadOnlyList<Grade>> GetBySubjectAsync(string subjectId, CancellationToken ct = default) => _inner.GetBySubjectAsync(subjectId, ct);
    public Task<IReadOnlyList<Grade>> GetByStudentSubjectAsync(string studentId, string subjectId, CancellationToken ct = default) => _inner.GetByStudentSubjectAsync(studentId, subjectId, ct);
    public Task<IReadOnlyList<Grade>> GetBySubjectForStudentsAsync(string subjectId, IEnumerable<string> studentIds, CancellationToken ct = default) => _inner.GetBySubjectForStudentsAsync(subjectId, studentIds, ct);
    public Task<IReadOnlyList<Grade>> GetBySubjectsAsync(IEnumerable<string> subjectIds, CancellationToken ct = default) => _inner.GetBySubjectsAsync(subjectIds, ct);
    public Task<IReadOnlyList<Grade>> GetByStudentsAsync(IEnumerable<string> studentIds, CancellationToken ct = default) => _inner.GetByStudentsAsync(studentIds, ct);
    public Task<IReadOnlyList<Grade>> GetBySessionAsync(string sessionId, CancellationToken ct = default) => _inner.GetBySessionAsync(sessionId, ct);
    public Task<bool> AnyBySubjectAsync(string subjectId, CancellationToken ct = default) => _inner.AnyBySubjectAsync(subjectId, ct);
    public Task<bool> AnyByProfessorAsync(string professorId, CancellationToken ct = default) => _inner.AnyByProfessorAsync(professorId, ct);
    public Task<long> CountAsync(CancellationToken ct = default) => _inner.CountAsync(ct);
    public Task EnsureIndexesAsync(CancellationToken ct = default) => _inner.EnsureIndexesAsync(ct);
    public Task SetDateForSessionAsync(string sessionId, DateTime date, CancellationToken ct = default) => _inner.SetDateForSessionAsync(sessionId, date, ct);
    public Task DeleteAllAsync(CancellationToken ct = default) => _inner.DeleteAllAsync(ct);

    public async Task CreateAsync(Grade grade, CancellationToken ct = default)
    {
        await _inner.CreateAsync(grade, ct);
        await WriteAsync([Entry(GradeAuditActions.Create, before: null, after: grade)], ct);
    }

    public async Task UpdateAsync(Grade grade, CancellationToken ct = default)
    {
        var before = Enabled ? await _inner.GetByIdAsync(grade.Id, ct) : null;
        await _inner.UpdateAsync(grade, ct);
        // Перенесення в іншу колонку чи зміна дати — не зміна балу, в журнал не пишемо.
        if (before is null
            || before.GradeValue != grade.GradeValue
            || before.Absent != grade.Absent
            || before.GradeType != grade.GradeType)
            await WriteAsync([Entry(GradeAuditActions.Update, before, grade)], ct);
    }

    public async Task DeleteAsync(string id, CancellationToken ct = default)
    {
        var before = Enabled ? await _inner.GetByIdAsync(id, ct) : null;
        await _inner.DeleteAsync(id, ct);
        if (before is not null)
            await WriteAsync([Entry(GradeAuditActions.Delete, before, after: null)], ct);
    }

    public async Task DeleteByStudentAsync(string studentId, CancellationToken ct = default)
    {
        var before = Enabled ? await _inner.GetByStudentAsync(studentId, ct) : Array.Empty<Grade>();
        await _inner.DeleteByStudentAsync(studentId, ct);
        await WriteAsync(before.Select(grade => Entry(GradeAuditActions.Delete, grade, after: null)).ToList(), ct);
    }

    public async Task DeleteBySessionAsync(string sessionId, CancellationToken ct = default)
    {
        var before = Enabled ? await _inner.GetBySessionAsync(sessionId, ct) : Array.Empty<Grade>();
        await _inner.DeleteBySessionAsync(sessionId, ct);
        await WriteAsync(before.Select(grade => Entry(GradeAuditActions.Delete, grade, after: null)).ToList(), ct);
    }

    private bool Enabled => !_context.Suppressed && !string.IsNullOrEmpty(_context.UserId);

    private Task WriteAsync(IReadOnlyCollection<GradeAudit> entries, CancellationToken ct) =>
        Enabled && entries.Count > 0 ? _audit.AddManyAsync(entries, ct) : Task.CompletedTask;

    private GradeAudit Entry(string action, Grade? before, Grade? after)
    {
        var source = after ?? before!;
        return new GradeAudit
        {
            At = DateTime.UtcNow,
            ActorUserId = _context.UserId,
            Action = action,
            GradeId = source.Id,
            StudentId = source.StudentId,
            SubjectId = source.SubjectId,
            GradeType = source.GradeType,
            OldValue = before?.GradeValue,
            NewValue = after?.GradeValue,
            OldAbsent = before?.Absent ?? false,
            NewAbsent = after?.Absent ?? false
        };
    }
}

public sealed class NoAuditContext : IAuditContext
{
    public string? UserId => null;
    public bool Suppressed { get; set; } = true;
}
