namespace Eger.Domain.Entities;

public class GradeAudit
{
    public string Id { get; set; } = null!;

    public DateTime At { get; set; }

    public string? ActorUserId { get; set; }

    public string Action { get; set; } = "";

    public string GradeId { get; set; } = "";

    public string StudentId { get; set; } = "";

    public string SubjectId { get; set; } = "";

    public string GradeType { get; set; } = "";

    public int? OldValue { get; set; }

    public int? NewValue { get; set; }

    public bool OldAbsent { get; set; }

    public bool NewAbsent { get; set; }
}

public static class GradeAuditActions
{
    public const string Create = "create";
    public const string Update = "update";
    public const string Delete = "delete";
}
