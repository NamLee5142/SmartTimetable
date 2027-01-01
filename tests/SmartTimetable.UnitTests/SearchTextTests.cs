using SmartTimetable.Domain.Common;

namespace SmartTimetable.UnitTests;

public sealed class SearchTextTests
{
    [Theory]
    [InlineData("Nguyễn Đức Ánh", "nguyen duc", true)]
    [InlineData("Nguyễn Đức Ánh", " ĐỨC ", true)]
    [InlineData("nguyen duc", "Nguyễn", true)]
    [InlineData("Nguyễn Đức Ánh", "đạt", false)]
    public void Accents_and_case_do_not_matter(string text, string search, bool expected) =>
        Assert.Equal(expected, SearchText.Contains(text, search));
}
