using SmartTimetable.Domain.Identity;

namespace SmartTimetable.UnitTests;

public class UserTests
{
    private static readonly DateTime Now = new(2026, 12, 27, 8, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("  Lan.Nguyen ", "LAN.NGUYEN")]
    [InlineData("đức", "ĐỨC")]
    [InlineData("a\u0301", "\u00C1")] // The same letter typed in two ways
    public void Usernames_are_compared_without_case_and_outer_spaces(string username, string expected) =>
        Assert.Equal(expected, User.NormalizeUsername(username));

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void A_username_is_required(string username) =>
        Assert.Throws<ArgumentException>(() => new User(username, "hash", "Lan", Now));

    [Fact]
    public void A_new_account_must_change_its_password_and_has_no_role()
    {
        var user = new User(" lan ", "hash", "Lan", Now);

        Assert.Equal("lan", user.Username);
        Assert.True(user.MustChangePassword);
        Assert.True(user.IsActive);
        Assert.Empty(user.Roles);
        Assert.NotEqual(user.SecurityStamp, new User("mai", "hash", "Mai", Now).SecurityStamp);
    }

    [Fact]
    public void Too_many_failures_lock_the_account_for_a_while()
    {
        var user = new User("lan", "hash", "Lan", Now);

        var results = Enumerable.Range(0, User.MaxFailedLogins).Select(_ => user.RegisterFailedLogin(Now)).ToArray();

        Assert.Equal([false, false, false, false, true], results);
        Assert.True(user.IsLockedOut(Now + User.LockoutDuration - TimeSpan.FromSeconds(1)));
        Assert.False(user.IsLockedOut(Now + User.LockoutDuration));
    }

    [Fact]
    public void Changing_the_password_ends_sessions_and_the_need_to_change_it()
    {
        var user = new User("lan", "hash", "Lan", Now);
        var stamp = user.SecurityStamp;

        user.ChangePassword("other");

        Assert.Equal("other", user.PasswordHash);
        Assert.NotEqual(stamp, user.SecurityStamp);
        Assert.False(user.MustChangePassword);
    }
}
