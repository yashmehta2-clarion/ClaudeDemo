using System.Net;
using UserManagement.Web.ViewModels;

namespace UserManagement.Tests;

public partial class AppFlowTests
{
    [Fact]
    public async Task Login_statistics_is_admin_only()
    {
        var anon = await NewClient().GetAsync("/LoginStats");
        Assert.Equal(HttpStatusCode.Redirect, anon.StatusCode);
        Assert.Contains("/Account/Login", anon.Headers.Location!.ToString());

        var c = NewClient();
        await RegisterAsync(c, "Nora", "Stats", "nora.stats@example.com", "User");
        await LoginAsync(c, "nora.stats@example.com", "Passw0rd!");
        var res = await c.GetAsync("/LoginStats");
        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        Assert.Contains("/Account/AccessDenied", res.Headers.Location!.ToString());

        Assert.DoesNotContain("Login Statistics", await c.GetStringAsync("/Users"));
    }

    [Fact]
    public async Task Login_and_logout_are_listed_in_login_statistics()
    {
        var user = NewClient();
        await RegisterAsync(user, "Lena", "Sessions", "lena.sessions@example.com", "User");
        var login = await LoginAsync(user, "lena.sessions@example.com", "Passw0rd!");
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        var logout = await PostFormAsync(user, "/Users", "/Account/Logout", new());
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);

        // A second, still-open session for the same user.
        await LoginAsync(user, "lena.sessions@example.com", "Passw0rd!");

        var admin = NewClient();
        await LoginAsync(admin, "admin@example.com", "Admin@12345");

        var html = await admin.GetStringAsync("/LoginStats?search=LENA.sessions&pageSize=50");
        Assert.Contains("Lena Sessions", html);
        Assert.Contains("mailto:lena.sessions@example.com", html);
        Assert.Contains("Logged out", html);
        Assert.Contains("text-bg-success\">Active<", html);
        Assert.Contains("Showing 1–2 of 2", html);

        var loggedOut = await admin.GetStringAsync("/LoginStats?search=lena.sessions&status=LoggedOut");
        Assert.Contains("Showing 1–1 of 1", loggedOut);
        Assert.DoesNotContain("text-bg-success\">Active<", loggedOut);

        // The admin's own current session is flagged.
        var own = await admin.GetStringAsync("/LoginStats?search=admin@example.com&status=Active");
        Assert.Contains("This session", own);

        // Sorting and an out-of-range date filter still render.
        Assert.Contains("No logins match your filter.", await admin.GetStringAsync("/LoginStats?search=lena.sessions&from=2000-01-01&to=2000-01-02"));
        Assert.Contains("Lena Sessions", await admin.GetStringAsync("/LoginStats?search=lena.sessions&sortBy=logout&sortDir=asc"));
    }

    [Fact]
    public async Task Role_change_keeps_session_tracking()
    {
        var user = NewClient();
        await RegisterAsync(user, "Kai", "Promoted", "kai.promoted@example.com", "User");
        await LoginAsync(user, "kai.promoted@example.com", "Passw0rd!");

        var admin = NewClient();
        await LoginAsync(admin, "admin@example.com", "Admin@12345");
        var list = await admin.GetStringAsync("/Users?search=kai.promoted");
        var id = System.Text.RegularExpressions.Regex.Match(list, "/Users/Edit/(\\d+)").Groups[1].Value;
        await PostFormAsync(admin, $"/Users/Edit/{id}", $"/Users/Edit/{id}", new()
        {
            ["FirstName"] = "Kai", ["LastName"] = "Promoted", ["Email"] = "kai.promoted@example.com", ["Role"] = "Admin"
        });

        // The refreshed cookie must still carry the session, so the user sees it as their own and logout is recorded.
        Assert.Contains("This session", await user.GetStringAsync("/LoginStats?search=kai.promoted"));
        await PostFormAsync(user, "/Users", "/Account/Logout", new());
        Assert.Contains("Logged out", await admin.GetStringAsync("/LoginStats?search=kai.promoted"));
    }

    [Theory]
    [InlineData(0, "0s")]
    [InlineData(42, "42s")]
    [InlineData(125, "2m 05s")]
    [InlineData(3 * 3600 + 7 * 60 + 9, "3h 07m")]
    [InlineData(26 * 3600 + 5 * 60, "1d 2h 05m")]
    [InlineData(-5, "0s")]
    public void Duration_is_formatted_compactly(int seconds, string expected) =>
        Assert.Equal(expected, LoginStatsViewModel.FormatDuration(TimeSpan.FromSeconds(seconds)));
}
