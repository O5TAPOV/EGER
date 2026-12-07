using Eger.Application.Exceptions;
using Eger.Domain.Entities;

namespace Eger.Application.Common;

public static class SubjectGroups
{
    public static bool Contains(Subject subject, string? group)
    {
        var value = group?.Trim() ?? "";
        return subject.Groups?.Any(item => string.Equals(item, value, StringComparison.OrdinalIgnoreCase)) == true;
    }

    // Старі дисципліни могли бути збережені без груп, тоді обмеження немає.
    public static void Ensure(Subject subject, string? group)
    {
        if (subject.Groups is not { Count: > 0 })
            return;
        if (!Contains(subject, group))
            throw new AppException(400, $"Дисципліна «{subject.Title}» не читається в групі {group?.Trim()}.");
    }
}
