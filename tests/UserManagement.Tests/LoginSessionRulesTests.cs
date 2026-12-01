using UserManagement.Web.Services;
using UserManagement.Web.ViewModels;

namespace UserManagement.Tests;

public class LoginSessionRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Status_is_logged_out_when_a_logout_time_exists()
        => Assert.Equal(LoginSessionStatus.LoggedOut, LoginSessionRules.StatusOf(Now.AddHours(-1), Now.AddHours(-1), Now));

    [Fact]
    public void Status_is_active_within_eight_hours_and_expired_after()
    {
        Assert.Equal(LoginSessionStatus.Active, LoginSessionRules.StatusOf(null, Now.AddHours(-8), Now));
        Assert.Equal(LoginSessionStatus.Expired, LoginSessionRules.StatusOf(null, Now.AddHours(-8).AddSeconds(-1), Now));
    }

    [Fact]
    public void Session_end_is_logout_last_activity_or_now_depending_on_status()
    {
        var logout = Now.AddHours(-2);
        Assert.Equal(logout, LoginSessionRules.EndOf(logout, Now.AddHours(-2), Now));
        Assert.Equal(Now.AddHours(-10), LoginSessionRules.EndOf(null, Now.AddHours(-10), Now));
        Assert.Equal(Now, LoginSessionRules.EndOf(null, Now.AddMinutes(-5), Now));
    }

    [Fact]
    public void Overlap_counts_only_the_part_inside_the_range()
    {
        var from = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        var to = from.AddDays(1);
        // Began yesterday 22:00, ended today 02:30: only 2h30m belongs to today.
        Assert.Equal(TimeSpan.FromMinutes(150), LoginSessionRules.OverlapWithin(from.AddHours(-2), from.AddHours(2.5), from, to));
        // Entirely outside the range.
        Assert.Equal(TimeSpan.Zero, LoginSessionRules.OverlapWithin(from.AddDays(-3), from.AddDays(-2), from, to));
        // Entirely inside the range.
        Assert.Equal(TimeSpan.FromHours(1), LoginSessionRules.OverlapWithin(from.AddHours(5), from.AddHours(6), from, to));
    }

    [Theory]
    [InlineData(35, "35s")]
    [InlineData(760, "12m 40s")]
    [InlineData(7500, "2h 05m")]
    [InlineData(93900, "1d 2h 05m")]
    public void Durations_are_formatted_compactly(int seconds, string expected)
        => Assert.Equal(expected, LoginSessionRules.FormatDuration(TimeSpan.FromSeconds(seconds)));

    [Theory]
    [InlineData(0, "0h 00m")]
    [InlineData(13200, "3h 40m")]
    [InlineData(66600, "18h 30m")]
    public void Hours_are_formatted_as_h_and_mm(int seconds, string expected)
        => Assert.Equal(expected, LoginSessionRules.FormatHours(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void Pie_shows_the_top_five_users_and_folds_the_rest_into_others()
    {
        var users = Enumerable.Range(1, 7)
            .Select(i => new UserHours(i, $"User {i}", TimeSpan.FromHours(8 - i))) // 7h, 6h, ... 1h
            .ToList();

        var slices = LoginSessionService.BuildPieSlices(users);

        Assert.Equal(6, slices.Count);
        Assert.Equal([1, 2, 3, 4, 5, 0], slices.Select(s => s.ColorIndex));
        Assert.Equal("Others (2)", slices[^1].Label);
        Assert.Equal(TimeSpan.FromHours(3), slices[^1].Hours); // 2h + 1h
        Assert.Equal(1.0, slices.Sum(s => s.Share), 6);
    }

    [Fact]
    public void Pie_is_empty_when_nobody_logged_in()
        => Assert.Empty(LoginSessionService.BuildPieSlices([]));
}
