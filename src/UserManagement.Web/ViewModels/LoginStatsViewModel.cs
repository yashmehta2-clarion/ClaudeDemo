using UserManagement.Web.Models;

namespace UserManagement.Web.ViewModels;

public class LoginStatsQuery
{
    public string? Search { get; set; }
    public LoginSessionStatus? Status { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public string SortBy { get; set; } = LoginStatsSortColumns.Login;
    public string SortDir { get; set; } = "desc";
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;

    public bool Descending => string.Equals(SortDir, "desc", StringComparison.OrdinalIgnoreCase);
}

public static class LoginStatsSortColumns
{
    public const string Name = "name";
    public const string Email = "email";
    public const string Login = "login";
    public const string Logout = "logout";

    public static readonly string[] All = [Name, Email, Login, Logout];
}

/// <summary>One grid row: a login session with its user and the computed end time and duration.</summary>
public class LoginStatRow
{
    public required int SessionId { get; init; }
    public required string FullName { get; init; }
    public required string Email { get; init; }
    public required UserRole Role { get; init; }
    public required DateTime LoginAtUtc { get; init; }
    /// <summary>Sign-out time, or for an expired session the last activity seen; null while active.</summary>
    public DateTime? EndedAtUtc { get; init; }
    public required LoginSessionStatus Status { get; init; }
    public required TimeSpan Duration { get; init; }
    public string? IpAddress { get; init; }
    public string? UserAgent { get; init; }
}

public class LoginStatsViewModel
{
    public required LoginStatsQuery Query { get; init; }
    public required IReadOnlyList<LoginStatRow> Rows { get; init; }
    public required int TotalCount { get; init; }
    public int? CurrentSessionId { get; init; }

    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)Query.PageSize));
    public static readonly int[] PageSizes = [5, 10, 25, 50];

    /// <summary>"2h 05m", "12m 40s", "35s".</summary>
    public static string FormatDuration(TimeSpan d)
    {
        if (d < TimeSpan.Zero) d = TimeSpan.Zero;
        if (d.TotalDays >= 1) return $"{(int)d.TotalDays}d {d.Hours}h {d.Minutes:00}m";
        if (d.TotalHours >= 1) return $"{(int)d.TotalHours}h {d.Minutes:00}m";
        if (d.TotalMinutes >= 1) return $"{d.Minutes}m {d.Seconds:00}s";
        return $"{d.Seconds}s";
    }
}
