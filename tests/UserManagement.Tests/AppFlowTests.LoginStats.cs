using System.Net;
using Microsoft.Extensions.DependencyInjection;
using UserManagement.Web.Data;
using UserManagement.Web.Models;

namespace UserManagement.Tests;

// Login Statistics: end-to-end tests, sharing the helpers in AppFlowTests.cs.
public partial class AppFlowTests
{
    private async Task<int> UserIdAsync(string email)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return db.Users.Single(u => u.Email == email).Id;
    }

    private async Task AddSessionAsync(string email, TimeSpan loginAgo, TimeSpan? logoutAgo, TimeSpan lastActivityAgo, string? ip = "10.0.0.7")
    {
        var userId = await UserIdAsync(email);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;
        db.LoginSessions.Add(new LoginSession
        {
            SessionId = Guid.NewGuid(), UserId = userId, LoginAtUtc = now - loginAgo, LastActivityUtc = now - lastActivityAgo,
            LogoutAtUtc = logoutAgo is null ? null : now - logoutAgo, IpAddress = ip
        });
        await db.SaveChangesAsync();
    }

    private async Task<HttpClient> AdminClientAsync()
    {
        var c = NewClient();
        await LoginAsync(c, "admin@example.com", "Admin@12345");
        return c;
    }

    [Fact]
    public async Task Login_statistics_is_admin_only_and_linked_in_the_sidebar_for_admins()
    {
        var anon = await NewClient().GetAsync("/LoginStats");
        Assert.Equal(HttpStatusCode.Redirect, anon.StatusCode);
        Assert.Contains("/Account/Login", anon.Headers.Location!.ToString());

        await RegisterAsync(NewClient(), "Stat", "Plain", "stats.plain@example.com", "User");
        var user = NewClient();
        await LoginAsync(user, "stats.plain@example.com", "Passw0rd!");
        var denied = await user.GetAsync("/LoginStats");
        Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
        Assert.Contains("/Account/AccessDenied", denied.Headers.Location!.ToString());
        Assert.DoesNotContain("Login Statistics", await user.GetStringAsync("/Users"));

        var admin = await AdminClientAsync();
        Assert.Contains("href=\"/LoginStats\"", await admin.GetStringAsync("/Users"));
        Assert.Contains("REPORTS", await admin.GetStringAsync("/Users"));
    }

    [Fact]
    public async Task Signing_in_creates_an_active_session_and_signing_out_closes_it()
    {
        await RegisterAsync(NewClient(), "Sess", "Tracker", "stats.tracker@example.com", "User");
        var admin = await AdminClientAsync();

        var user = NewClient();
        await LoginAsync(user, "stats.tracker@example.com", "Passw0rd!");

        var page = await admin.GetStringAsync("/LoginStats?search=stats.tracker");
        Assert.Contains("mailto:stats.tracker@example.com", page);
        Assert.Contains("badge text-bg-success\">Active", page);

        await PostFormAsync(user, "/Users", "/Account/Logout", new());
        page = await admin.GetStringAsync("/LoginStats?search=stats.tracker");
        Assert.Contains("badge text-bg-secondary\">Logged out", page);
        Assert.DoesNotContain("badge text-bg-success\">Active", page);
    }

    [Fact]
    public async Task The_admins_own_row_is_marked_this_session()
    {
        var admin = await AdminClientAsync();
        Assert.Contains("This session", await admin.GetStringAsync("/LoginStats?search=admin@example.com"));
    }

    [Fact]
    public async Task Status_filter_separates_active_logged_out_and_expired_sessions()
    {
        await RegisterAsync(NewClient(), "Status", "Mix", "stats.mix@example.com", "User");
        await AddSessionAsync("stats.mix@example.com", TimeSpan.FromHours(1), null, TimeSpan.FromMinutes(1));                 // active
        await AddSessionAsync("stats.mix@example.com", TimeSpan.FromHours(3), TimeSpan.FromHours(2), TimeSpan.FromHours(2));   // logged out
        await AddSessionAsync("stats.mix@example.com", TimeSpan.FromHours(30), null, TimeSpan.FromHours(20));                  // expired
        var admin = await AdminClientAsync();

        var expired = await admin.GetStringAsync("/LoginStats?search=stats.mix&status=Expired");
        Assert.Contains("badge text-bg-warning\">Expired", expired);
        Assert.DoesNotContain("badge text-bg-success\">Active", expired);
        Assert.DoesNotContain("badge text-bg-secondary\">Logged out", expired);

        var active = await admin.GetStringAsync("/LoginStats?search=stats.mix&status=Active");
        Assert.Contains("badge text-bg-success\">Active", active);
        Assert.DoesNotContain("text-bg-warning\">Expired", active);

        var all = await admin.GetStringAsync("/LoginStats?search=STATS.MIX"); // search ignores case
        Assert.Contains("text-bg-warning\">Expired", all);
        Assert.Contains("text-bg-secondary\">Logged out", all);
    }

    [Fact]
    public async Task Empty_filter_shows_the_empty_row_and_the_footnote()
    {
        var admin = await AdminClientAsync();
        var page = await admin.GetStringAsync("/LoginStats?search=nobody.matches.this");
        Assert.Contains("No logins match your filter.", page);
        Assert.Contains("Expired</strong> sessions were never signed out", page);
        Assert.Contains("Showing 0–0 of 0", page);
    }

    [Fact]
    public async Task Selecting_a_user_switches_the_bar_chart_to_days_and_dates_are_swapped_when_reversed()
    {
        await RegisterAsync(NewClient(), "Day", "Chart", "stats.days@example.com", "User");
        await AddSessionAsync("stats.days@example.com", TimeSpan.FromHours(2), TimeSpan.FromHours(1), TimeSpan.FromHours(1));
        var id = await UserIdAsync("stats.days@example.com");
        var admin = await AdminClientAsync();

        var page = await admin.GetStringAsync($"/LoginStats?userId={id}");
        Assert.Contains("Day Chart", page);
        Assert.Contains("hours per day", page);
        Assert.Equal(7, System.Text.RegularExpressions.Regex.Matches(page, "class=\"chart-day\"").Count); // default: last 7 days, zeros included

        var today = DateTime.Now.Date;
        var swapped = await admin.GetStringAsync($"/LoginStats?from={today:yyyy-MM-dd}&to={today.AddDays(-2):yyyy-MM-dd}");
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/LoginStats?from={today:yyyy-MM-dd}&to={today.AddDays(-2):yyyy-MM-dd}")).StatusCode);
        Assert.Contains(today.AddDays(-2).ToString("dd MMM yyyy") + " – " + today.ToString("dd MMM yyyy"), swapped);
    }

    [Fact]
    public async Task Sorting_and_paging_parameters_are_accepted_and_invalid_ones_fall_back()
    {
        var admin = await AdminClientAsync();
        Assert.Contains("aria-sort=\"ascending\"", await admin.GetStringAsync("/LoginStats?sortBy=email&sortDir=asc"));
        var fallback = await admin.GetStringAsync("/LoginStats?sortBy=bogus&pageSize=7&page=-3");
        Assert.Contains("aria-sort=\"descending\"", fallback); // default: login date, newest first
    }

    [Fact]
    public async Task Deleting_a_user_removes_their_login_sessions()
    {
        const string email = "stats.deleted@example.com";
        await RegisterAsync(NewClient(), "Gone", "Soon", email, "User");
        await AddSessionAsync(email, TimeSpan.FromHours(1), null, TimeSpan.FromMinutes(1));
        var id = await UserIdAsync(email);
        var admin = await AdminClientAsync();
        Assert.Contains("mailto:" + email, await admin.GetStringAsync("/LoginStats?search=stats.deleted"));

        var del = await PostFormAsync(admin, "/Users", "/Users/Delete", new() { ["id"] = id.ToString() });
        Assert.Equal(HttpStatusCode.Redirect, del.StatusCode);
        Assert.DoesNotContain("mailto:" + email, await admin.GetStringAsync("/LoginStats?search=stats.deleted"));
    }
}
