using SmartTimetable.Domain.Identity;

namespace SmartTimetable.UnitTests;

public class AccountRulesTests
{
    [Theory]
    [InlineData("lan", null)]
    [InlineData(" lan ", null)]
    [InlineData("đức.nguyễn", null)]
    [InlineData(null, "length")]
    [InlineData("ab", "length")]
    [InlineData("lan nguyen", "characters")]
    [InlineData("lan\u0007a", "characters")]
    public void Username(string? username, string? expected) =>
        Assert.Equal(expected, AccountRules.CheckUsername(username));

    [Theory]
    [InlineData("Nguyễn Thị Lan", null)]
    [InlineData(" ", "length")]
    [InlineData(null, "length")]
    public void Display_name(string? displayName, string? expected) =>
        Assert.Equal(expected, AccountRules.CheckDisplayName(displayName));

    [Theory]
    [InlineData("12345678", null)]
    [InlineData("một câu dài dễ nhớ", null)]
    [InlineData(null, "length")]
    [InlineData("1234567", "length")]
    [InlineData("        ", "blank")]
    [InlineData("LAN.nguyen", "same_as_username")]
    public void New_password(string? password, string? expected) =>
        Assert.Equal(expected, AccountRules.CheckNewPassword(password, "lan.nguyen"));

    [Fact]
    public void Roles()
    {
        Assert.Null(AccountRules.CheckRoles([RoleCodes.Teacher, RoleCodes.Principal]));
        Assert.Equal("required", AccountRules.CheckRoles(null));
        Assert.Equal("required", AccountRules.CheckRoles([]));
        Assert.Equal("unknown", AccountRules.CheckRoles([RoleCodes.Teacher, "OWNER"]));
    }

    [Fact]
    public void Overlong_values_are_rejected()
    {
        Assert.Equal("length", AccountRules.CheckUsername(new string('a', 51)));
        Assert.Equal("length", AccountRules.CheckDisplayName(new string('a', 101)));
        Assert.Equal("length", AccountRules.CheckNewPassword(new string('a', 129), "lan"));
    }
}
