using Eger.Application.Abstractions;
using Eger.Application.Exceptions;

namespace Eger.Application.Common;

public static class SheetLock
{
    // Позначка «заповнений остаточно» раніше була лише галочкою в інтерфейсі,
    // а сервер далі приймав будь-які зміни. Тепер закритий журнал змінити не можна.
    public static async Task EnsureOpenAsync(IJournalSheetRepository sheets, string subjectId, string? group, CancellationToken ct)
    {
        var value = group?.Trim() ?? "";
        if (value.Length == 0)
            return;
        var sheet = await sheets.GetBySubjectGroupAsync(subjectId, value, ct);
        if (sheet?.Finalized == true)
            throw new AppException(409, "Журнал позначено як заповнений остаточно. Зніміть позначку, щоб внести зміни.");
    }
}
