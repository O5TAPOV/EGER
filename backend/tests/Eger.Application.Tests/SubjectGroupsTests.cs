using Eger.Application.Common;
using Eger.Application.Exceptions;
using Eger.Domain.Entities;

namespace Eger.Application.Tests;

public class SubjectGroupsTests
{
    private static Subject WithGroups(params string[] groups) => new()
    {
        Id = "1",
        Title = "Теорія баз даних",
        Groups = groups.ToList()
    };

    [Fact]
    public void Group_match_ignores_case_and_spaces()
    {
        Assert.True(SubjectGroups.Contains(WithGroups("3СОІ"), " 3соі "));
    }

    [Fact]
    public void Foreign_group_is_rejected()
    {
        var error = Assert.Throws<AppException>(() => SubjectGroups.Ensure(WithGroups("3СОІ"), "3СОМ"));
        Assert.Equal(400, error.StatusCode);
    }

    [Fact]
    public void Subject_without_groups_accepts_any_group()
    {
        SubjectGroups.Ensure(WithGroups(), "КН-22");
    }
}
