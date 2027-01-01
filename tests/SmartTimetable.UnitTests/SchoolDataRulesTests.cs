using SmartTimetable.Domain.Academic;

namespace SmartTimetable.UnitTests;

public sealed class SchoolDataRulesTests
{
    [Theory]
    [InlineData(" gv01 ", null)]
    [InlineData("", "length")]
    [InlineData(null, "length")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTU", "length")]
    [InlineData("GV 01", "characters")]
    public void Codes_are_short_and_have_no_spaces(string? code, string? expected) =>
        Assert.Equal(expected, SchoolDataRules.CheckCode(code));

    [Fact]
    public void Codes_ignore_upper_and_lower_case() =>
        Assert.Equal("ĐL01", SchoolDataRules.NormalizeCode(" đl01 "));

    [Theory]
    [InlineData("10 Toán", null)]
    [InlineData(" ", "length")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTU", "length")]
    public void Class_names_are_short(string name, string? expected) =>
        Assert.Equal(expected, SchoolDataRules.CheckClassName(name));

    [Theory]
    [InlineData(null, "required")]
    [InlineData(0, "range")]
    [InlineData(10, null)]
    [InlineData(13, "range")]
    public void Grades_are_checked(int? grade, string? expected) =>
        Assert.Equal(expected, SchoolDataRules.CheckGrade(grade));

    [Theory]
    [InlineData(RoomNeed.Special, null, "required")]
    [InlineData(RoomNeed.Special, 1L, null)]
    [InlineData(RoomNeed.Standard, 1L, "not_allowed")]
    [InlineData(RoomNeed.None, null, null)]
    public void Only_special_rooms_have_a_type(RoomNeed need, long? type, string? expected) =>
        Assert.Equal(expected, SchoolDataRules.CheckRoomType(need, type));
}
