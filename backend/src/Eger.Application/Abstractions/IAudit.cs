using Eger.Domain.Entities;

namespace Eger.Application.Abstractions;

// Хто зараз виконує запит. Suppressed вимикає журнал (генерація демо-даних).
public interface IAuditContext
{
    string? UserId { get; }
    bool Suppressed { get; set; }
}

public interface IGradeAuditRepository
{
    Task AddManyAsync(IReadOnlyCollection<GradeAudit> entries, CancellationToken ct = default);
    Task<IReadOnlyList<GradeAudit>> ListAsync(string? subjectId, string? studentId, int limit, CancellationToken ct = default);
    Task EnsureIndexesAsync(CancellationToken ct = default);
}
