using Eger.Application.Abstractions;
using Eger.Application.Common;
using Eger.Application.Dtos;
using Eger.Domain;
using Eger.Domain.Entities;

namespace Eger.Application.Services;

public class AuditService
{
    private readonly IGradeAuditRepository _audit;
    private readonly IUserRepository _users;
    private readonly IProfessorRepository _professors;
    private readonly IStudentRepository _students;
    private readonly ISubjectRepository _subjects;

    public AuditService(
        IGradeAuditRepository audit,
        IUserRepository users,
        IProfessorRepository professors,
        IStudentRepository students,
        ISubjectRepository subjects)
    {
        _audit = audit;
        _users = users;
        _professors = professors;
        _students = students;
        _subjects = subjects;
    }

    public async Task<IReadOnlyList<GradeAuditResponse>> ListAsync(
        string? subjectId,
        string? studentId,
        int? limit,
        CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(subjectId))
            Ids.Ensure(subjectId);
        if (!string.IsNullOrWhiteSpace(studentId))
            Ids.Ensure(studentId);

        var take = Math.Clamp(limit ?? 200, 1, 500);
        var entries = await _audit.ListAsync(subjectId, studentId, take, ct);

        var actorIds = entries.Select(entry => entry.ActorUserId).OfType<string>().Distinct().ToList();
        var users = (await _users.GetByIdsAsync(actorIds, ct)).ToDictionary(user => user.Id);
        var professors = new Dictionary<string, string>();
        foreach (var userId in actorIds)
        {
            var professor = await _professors.GetByUserIdAsync(userId, ct);
            if (professor is not null)
                professors[userId] = professor.FullName;
        }

        var students = (await _students.GetByIdsAsync(entries.Select(entry => entry.StudentId), ct))
            .ToDictionary(student => student.Id);
        var subjects = (await _subjects.GetAllAsync(ct)).ToDictionary(subject => subject.Id, subject => subject.Title);

        return entries.Select(entry =>
        {
            students.TryGetValue(entry.StudentId, out var student);
            return new GradeAuditResponse
            {
                Id = entry.Id,
                At = entry.At,
                Action = entry.Action,
                ActorName = ActorName(entry.ActorUserId, users, professors),
                StudentId = entry.StudentId,
                StudentName = student?.FullName ?? "—",
                Group = student?.Group ?? "",
                SubjectId = entry.SubjectId,
                SubjectTitle = subjects.GetValueOrDefault(entry.SubjectId, "—"),
                GradeType = entry.GradeType,
                OldValue = Display(entry.OldValue, entry.OldAbsent),
                NewValue = Display(entry.NewValue, entry.NewAbsent)
            };
        }).ToList();
    }

    private static string ActorName(string? userId, IReadOnlyDictionary<string, User> users, IReadOnlyDictionary<string, string> professors)
    {
        if (userId is null)
            return "Система";
        if (professors.TryGetValue(userId, out var name))
            return name;
        if (users.TryGetValue(userId, out var user))
            return user.Role == Roles.Admin ? "Адміністратор" : user.Email;
        return "Видалений користувач";
    }

    private static string Display(int? value, bool absent) =>
        absent ? "н" : value?.ToString() ?? "";
}
