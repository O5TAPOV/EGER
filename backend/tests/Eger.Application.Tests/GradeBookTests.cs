using Eger.Application.Common;
using Eger.Domain;
using Eger.Domain.Entities;

namespace Eger.Application.Tests;

public class GradeBookTests
{
    private static readonly GradingSettings Settings = new() { PassThreshold = 50, CurrentMax = 80, FinalMax = 20 };
    private static readonly DateTime Start = new(2025, 9, 1, 0, 0, 0, DateTimeKind.Utc);
    private static int _nextId;

    private static Grade G(string type, int value, int day = 0, bool absent = false) => new()
    {
        Id = (++_nextId).ToString("D24"),
        StudentId = "s",
        SubjectId = "sub",
        ProfessorId = "p",
        GradeType = type,
        GradeValue = value,
        Date = Start.AddDays(day),
        Absent = absent
    };

    [Fact]
    public void Empty_journal_has_no_final_and_no_risk()
    {
        var standing = GradeBook.Evaluate([], Settings);

        Assert.Equal(0, standing.Total);
        Assert.False(standing.HasFinal);
        Assert.False(standing.CannotReach);
        Assert.False(standing.Debt);
        Assert.Equal("набрано на зараз", standing.Outcome);
    }

    [Fact]
    public void Current_points_sum_all_current_types()
    {
        var standing = GradeBook.Evaluate(
        [
            G(GradeTypes.Attendance, 10),
            G(GradeTypes.Homework, 20, 1),
            G(GradeTypes.Practical, 15, 2),
            G(GradeTypes.Module, 25, 3)
        ], Settings);

        Assert.Equal(70, standing.CurrentPoints);
        Assert.Equal(70, standing.Total);
        Assert.Null(standing.Ects);
    }

    [Fact]
    public void Exam_adds_to_total_and_gives_ects_and_national_score()
    {
        var standing = GradeBook.Evaluate([G(GradeTypes.Module, 75), G(GradeTypes.Exam, 15, 1)], Settings);

        Assert.True(standing.HasFinal);
        Assert.Equal(90, standing.Total);
        Assert.Equal("A", standing.Ects);
        Assert.Equal(5, standing.NationalScore);
        Assert.Equal("відмінно", standing.Outcome);
    }

    [Fact]
    public void Total_below_threshold_after_final_is_debt()
    {
        var standing = GradeBook.Evaluate([G(GradeTypes.Module, 30), G(GradeTypes.Exam, 10, 1)], Settings);

        Assert.True(standing.Debt);
        Assert.Equal("FX", standing.Ects);
    }

    [Fact]
    public void Student_who_cannot_reach_threshold_is_flagged_before_final()
    {
        var standing = GradeBook.Evaluate([G(GradeTypes.Attendance, 20)], Settings);

        Assert.False(standing.HasFinal);
        Assert.True(standing.CannotReach);
    }

    [Fact]
    public void Retake_replaces_first_attempt_in_total()
    {
        var standing = GradeBook.Evaluate(
        [
            G(GradeTypes.Module, 40),
            G(GradeTypes.Exam, 5, 1),
            G(GradeTypes.Retake, 15, 10)
        ], Settings);

        Assert.Equal(5, standing.AttemptPoints);
        Assert.Equal(15, standing.FinalPoints);
        Assert.Equal(55, standing.Total);
        Assert.True(standing.HasRetake);
        Assert.False(standing.Debt);
    }

    [Fact]
    public void Credit_is_pass_or_fail_without_national_score()
    {
        var standing = GradeBook.Evaluate([G(GradeTypes.Practical, 60), G(GradeTypes.Credit, 10, 1)], Settings);

        Assert.Equal("зараховано", standing.Outcome);
        Assert.Equal("D", standing.Ects);
        Assert.Null(standing.NationalScore);
    }

    [Fact]
    public void Points_over_limits_are_reported_instead_of_grade()
    {
        var standing = GradeBook.Evaluate([G(GradeTypes.Practical, 85)], Settings);

        Assert.False(standing.WithinLimits);
        Assert.Equal("перевищення", standing.Outcome);
    }

    [Fact]
    public void Journal_lines_skip_absences_and_replaced_attempt_in_running_total()
    {
        var lines = GradeBook.Lines(
        [
            G(GradeTypes.Attendance, 2),
            G(GradeTypes.Attendance, 0, 1, absent: true),
            G(GradeTypes.Exam, 10, 2),
            G(GradeTypes.Retake, 15, 3)
        ]);

        Assert.Equal("2,2,2,17", string.Join(",", lines.Select(line => line.RunningTotal)));
        Assert.Equal("False,False,True,True", string.Join(",", lines.Select(line => line.IsFinal)));
    }

    [Fact]
    public void Sum_below_raised_threshold_is_FX_and_debt_not_E()
    {
        var strict = new GradingSettings { PassThreshold = 60, CurrentMax = 80, FinalMax = 20 };

        var standing = GradeBook.Evaluate([G(GradeTypes.Module, 45), G(GradeTypes.Exam, 10, 1)], strict);

        Assert.Equal(55, standing.Total);
        Assert.True(standing.Debt);
        Assert.Equal("FX", standing.Ects);
        Assert.Equal(2, standing.NationalScore);
    }

    [Fact]
    public void Sum_at_lowered_threshold_is_positive_E()
    {
        var lenient = new GradingSettings { PassThreshold = 45, CurrentMax = 80, FinalMax = 20 };

        var standing = GradeBook.Evaluate([G(GradeTypes.Module, 35), G(GradeTypes.Exam, 10, 1)], lenient);

        Assert.Equal(45, standing.Total);
        Assert.False(standing.Debt);
        Assert.Equal("E", standing.Ects);
        Assert.Equal(3, standing.NationalScore);
    }

    [Fact]
    public void Journal_running_total_with_two_retakes_matches_card_total()
    {
        var rows = new List<Grade>
        {
            G(GradeTypes.Module, 40),
            G(GradeTypes.Exam, 5, 1),
            G(GradeTypes.Retake, 8, 5),
            G(GradeTypes.Retake, 15, 10)
        };

        var lines = GradeBook.Lines(rows);
        var standing = GradeBook.Evaluate(rows, Settings);

        Assert.Equal("40,40,40,55", string.Join(",", lines.Select(line => line.RunningTotal)));
        Assert.Equal(standing.Total, lines[^1].RunningTotal);
    }

    [Theory]
    [InlineData(100, "A", 5)]
    [InlineData(90, "A", 5)]
    [InlineData(89, "B", 4)]
    [InlineData(80, "B", 4)]
    [InlineData(79, "C", 4)]
    [InlineData(75, "C", 4)]
    [InlineData(74, "D", 3)]
    [InlineData(60, "D", 3)]
    [InlineData(59, "E", 3)]
    [InlineData(50, "E", 3)]
    [InlineData(49, "FX", 2)]
    [InlineData(35, "FX", 2)]
    [InlineData(34, "F", 2)]
    [InlineData(0, "F", 2)]
    public void Band_boundaries_follow_ects_table(int total, string letter, int nationalScore)
    {
        var band = GradeBook.BandFor(total);
        Assert.Equal(letter, band.Letter);
        Assert.Equal(nationalScore, band.NationalScore);
    }

    [Theory]
    [InlineData(new int[0], 0)]
    [InlineData(new[] { 70, 81 }, 75.5)]
    [InlineData(new[] { 1, 1, 2 }, 1.3)]
    public void Average_is_rounded_to_one_decimal(int[] totals, double expected)
    {
        Assert.Equal(expected, GradeBook.Average(totals));
    }
}
