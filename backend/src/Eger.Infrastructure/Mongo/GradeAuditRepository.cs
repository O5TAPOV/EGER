using Eger.Application.Abstractions;
using Eger.Domain.Entities;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Eger.Infrastructure.Mongo;

public class GradeAuditRepository : IGradeAuditRepository
{
    private readonly MongoContext _context;

    public GradeAuditRepository(MongoContext context) => _context = context;

    public async Task AddManyAsync(IReadOnlyCollection<GradeAudit> entries, CancellationToken ct = default)
    {
        if (entries.Count == 0)
            return;
        foreach (var entry in entries.Where(entry => string.IsNullOrEmpty(entry.Id)))
            entry.Id = ObjectId.GenerateNewId().ToString();
        await _context.GradeAudit.InsertManyAsync(entries, cancellationToken: ct);
    }

    public async Task<IReadOnlyList<GradeAudit>> ListAsync(string? subjectId, string? studentId, int limit, CancellationToken ct = default)
    {
        var filter = Builders<GradeAudit>.Filter.Empty;
        if (!string.IsNullOrWhiteSpace(subjectId))
            filter &= Builders<GradeAudit>.Filter.Eq(x => x.SubjectId, subjectId);
        if (!string.IsNullOrWhiteSpace(studentId))
            filter &= Builders<GradeAudit>.Filter.Eq(x => x.StudentId, studentId);
        return await _context.GradeAudit
            .Find(filter)
            .SortByDescending(x => x.At)
            .Limit(limit)
            .ToListAsync(ct);
    }

    public Task EnsureIndexesAsync(CancellationToken ct = default) =>
        _context.GradeAudit.Indexes.CreateManyAsync(
        [
            new CreateIndexModel<GradeAudit>(
                Builders<GradeAudit>.IndexKeys.Descending(x => x.At),
                new CreateIndexOptions { Name = "ix_audit_at" }),
            new CreateIndexModel<GradeAudit>(
                Builders<GradeAudit>.IndexKeys.Ascending(x => x.SubjectId).Descending(x => x.At),
                new CreateIndexOptions { Name = "ix_audit_subject_at" })
        ], ct);
}
