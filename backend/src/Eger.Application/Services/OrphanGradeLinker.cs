using Eger.Application.Abstractions;
using Eger.Domain;
using Eger.Domain.Entities;

namespace Eger.Application.Services;

// Оцінки, виставлені через /api/grades, не прив'язані до колонки відомості.
// Раніше їх "підбирав" GET-запит відомості, тобто читання змінювало базу.
// Тепер це робиться одразу після запису і один раз під час старту API.
public class OrphanGradeLinker
{
    private readonly ISubjectRepository _subjects;
    private readonly IStudentRepository _students;
    private readonly IClassSessionRepository _sessions;
    private readonly IGradeRepository _grades;

    public OrphanGradeLinker(
        ISubjectRepository subjects,
        IStudentRepository students,
        IClassSessionRepository sessions,
        IGradeRepository grades)
    {
        _subjects = subjects;
        _students = students;
        _sessions = sessions;
        _grades = grades;
    }

    public async Task LinkAllAsync(CancellationToken ct = default)
    {
        foreach (var subject in await _subjects.GetAllAsync(ct))
        {
            foreach (var group in subject.Groups ?? [])
                await LinkAsync(subject.Id, group, ct);
        }
    }

    public async Task LinkAsync(string subjectId, string group, CancellationToken ct = default)
    {
        var studentIds = (await _students.GetByGroupAsync(group, ct)).Select(student => student.Id).ToList();
        if (studentIds.Count == 0)
            return;
        var sessions = (await _sessions.GetBySubjectGroupAsync(subjectId, group, ct)).ToList();
        var known = sessions.Select(session => session.Id).ToHashSet();
        var orphans = (await _grades.GetBySubjectForStudentsAsync(subjectId, studentIds, ct))
            .Where(grade => string.IsNullOrEmpty(grade.SessionId) || !known.Contains(grade.SessionId))
            .ToList();
        if (orphans.Count == 0)
            return;

        foreach (var bucket in orphans.GroupBy(grade => (grade.Date.Date, grade.GradeType)))
        {
            var session = sessions.FirstOrDefault(item =>
                item.Date.Date == bucket.Key.Date && item.GradeType == bucket.Key.GradeType);
            if (session is null && GradeTypes.IsFinal(bucket.Key.GradeType))
                session = sessions.FirstOrDefault(item => GradeTypes.IsFinal(item.GradeType));
            if (session is null)
            {
                session = NewColumn(subjectId, group, bucket.Key.Date, bucket.Key.GradeType, bucket.ToList(), sessions);
                await _sessions.CreateAsync(session, ct);
                sessions.Add(session);
            }

            foreach (var grade in bucket)
            {
                grade.SessionId = session.Id;
                await _grades.UpdateAsync(grade, ct);
            }
        }
    }

    private static ClassSession NewColumn(
        string subjectId,
        string group,
        DateTime day,
        string gradeType,
        IReadOnlyList<Grade> grades,
        IReadOnlyList<ClassSession> existing)
    {
        var kind = JournalColumns.FromGradeType(gradeType);
        var number = existing.Count(item => JournalColumns.KindOf(item) == kind) + 1;
        var code = "";
        string? legend = null;
        if (kind == JournalColumns.Control)
        {
            code = gradeType switch
            {
                GradeTypes.Homework => number == 1 ? "ДЗ" : $"ДЗ{number}",
                GradeTypes.Module => number == 1 ? "КР" : $"КР{number}",
                _ => $"К{number}"
            };
            legend = gradeType;
        }

        return new ClassSession
        {
            SubjectId = subjectId,
            Group = group,
            Date = DateTime.SpecifyKind(day, DateTimeKind.Utc),
            GradeType = gradeType,
            ColumnKind = kind,
            Number = number,
            Code = code,
            Legend = legend,
            MaxPoints = Math.Max(1, grades.Where(grade => !grade.Absent).Select(grade => grade.GradeValue).DefaultIfEmpty(1).Max())
        };
    }
}
