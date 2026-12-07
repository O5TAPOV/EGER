using Eger.Application.Common;
using Eger.Domain;
using Eger.Domain.Entities;

namespace Eger.Application.Tests;

public class PointGuardTests
{
    private static readonly GradingSettings Settings = new() { PassThreshold = 50, CurrentMax = 80, FinalMax = 20 };

    private static Grade G(string type, int value, int day) => new()
    {
        Id = day.ToString("D24"),
        StudentId = "s",
        SubjectId = "sub",
        ProfessorId = "p",
        GradeType = type,
        GradeValue = value,
        Date = new DateTime(2025, 9, 1, 0, 0, 0, DateTimeKind.Utc).AddDays(day)
    };

    [Fact]
    public void Valid_standing_has_no_warnings()
    {
        var standing = GradeBook.Evaluate([G(GradeTypes.Module, 80, 1), G(GradeTypes.Exam, 20, 2)], Settings);

        Assert.Empty(PointGuard.Describe("Іваненко", standing, Settings));
    }

    [Fact]
    public void Final_over_max_and_total_over_100_both_warn()
    {
        var standing = GradeBook.Evaluate([G(GradeTypes.Module, 80, 1), G(GradeTypes.Exam, 25, 2)], Settings);

        var messages = PointGuard.Describe("Іваненко", standing, Settings);

        Assert.Equal(2, messages.Count);
        Assert.Contains(messages, message => message.Contains("Підсумок"));
        Assert.Contains(messages, message => message.Contains("перевищує 100"));
    }

    [Fact]
    public void Current_over_max_warns()
    {
        var standing = GradeBook.Evaluate([G(GradeTypes.Module, 81, 1)], Settings);

        var message = Assert.Single(PointGuard.Describe("Іваненко", standing, Settings));
        Assert.Contains("Поточні бали", message);
    }
}
