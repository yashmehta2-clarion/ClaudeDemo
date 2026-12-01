using UserManagement.Web.Models;
using UserManagement.Web.Services;

namespace UserManagement.Web.ViewModels;

public class LoginStatsQuery
{
    /// <summary>Grid only.</summary>
    public string? Search { get; set; }
    /// <summary>Grid only.</summary>
    public LoginSessionStatus? Status { get; set; }
    /// <summary>Charts and grid.</summary>
    public int? UserId { get; set; }
    /// <summary>Charts and grid: first login day (server local time).</summary>
    public DateOnly? From { get; set; }
    /// <summary>Charts and grid: last login day (server local time).</summary>
    public DateOnly? To { get; set; }
    public string SortBy { get; set; } = LoginStatsSortColumns.Login;
    public string SortDir { get; set; } = "desc";
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;

    public bool Descending => string.Equals(SortDir, "desc", StringComparison.OrdinalIgnoreCase);
}

public static class LoginStatsSortColumns
{
    public const string User = "user";
    public const string Email = "email";
    public const string Login = "login";
    public const string Logout = "logout";

    public static readonly string[] All = [User, Email, Login, Logout];
}

public record LoginSessionRow(
    int Id, Guid SessionId, int UserId, string FullName, string Email, UserRole Role,
    DateTime LoginLocal, DateTime? LogoutLocal, TimeSpan Duration, LoginSessionStatus Status, string? IpAddress);

public record UserHours(int UserId, string Name, TimeSpan Hours);

public record DayHours(DateOnly Day, TimeSpan Hours, bool IsToday);

/// <summary><paramref name="ColorIndex"/> is 1-5 for the top five users and 0 for "Others".</summary>
public record PieSlice(string Label, int? UserId, TimeSpan Hours, double Share, int ColorIndex);

public class LoginStatsViewModel
{
    public required LoginStatsQuery Query { get; init; }
    public required IReadOnlyList<LoginSessionRow> Rows { get; init; }
    public required int TotalCount { get; init; }
    public required IReadOnlyList<(int Id, string Name)> UserOptions { get; init; }
    public Guid? CurrentSessionId { get; init; }

    // Bar chart: the range it covers, then either one bar per user or one bar per day.
    public required DateOnly ChartFrom { get; init; }
    public required DateOnly ChartTo { get; init; }
    public string? SelectedUserName { get; init; }
    public IReadOnlyList<UserHours> BarUsers { get; init; } = [];
    public int MoreUsers { get; init; }
    public IReadOnlyList<DayHours> BarDays { get; init; } = [];

    // Today's pie.
    public IReadOnlyList<PieSlice> PieSlices { get; init; } = [];
    public TimeSpan PieTotal { get; init; }
    public int PieUserCount { get; init; }
    public DateTime AsOfLocal { get; init; }

    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)Query.PageSize));
    public static readonly int[] PageSizes = [5, 10, 25, 50];
}
