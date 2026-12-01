namespace UserManagement.Web.Services;

public enum LoginSessionStatus { Active, LoggedOut, Expired }

/// <summary>Pure rules for login sessions, kept free of the database so they can be unit tested.</summary>
public static class LoginSessionRules
{
    /// <summary>Also the auth cookie's sliding lifetime: a session unused for this long has expired.</summary>
    public static readonly TimeSpan ActiveWindow = TimeSpan.FromHours(8);

    /// <summary>Claim that carries the <see cref="Models.LoginSession.SessionId"/> in the auth cookie.</summary>
    public const string SessionClaim = "sid";

    public static LoginSessionStatus StatusOf(DateTime? logoutUtc, DateTime lastActivityUtc, DateTime nowUtc) =>
        logoutUtc is not null ? LoginSessionStatus.LoggedOut
        : nowUtc - lastActivityUtc > ActiveWindow ? LoginSessionStatus.Expired
        : LoginSessionStatus.Active;

    /// <summary>Exact sign-out time, the last activity for an expired session, or now for an active one.</summary>
    public static DateTime EndOf(DateTime? logoutUtc, DateTime lastActivityUtc, DateTime nowUtc) =>
        StatusOf(logoutUtc, lastActivityUtc, nowUtc) switch
        {
            LoginSessionStatus.LoggedOut => logoutUtc!.Value,
            LoginSessionStatus.Expired => lastActivityUtc,
            _ => nowUtc
        };

    /// <summary>The part of [loginUtc, endUtc] that lies inside [fromUtc, toUtc).</summary>
    public static TimeSpan OverlapWithin(DateTime loginUtc, DateTime endUtc, DateTime fromUtc, DateTime toUtc)
    {
        var start = loginUtc > fromUtc ? loginUtc : fromUtc;
        var end = endUtc < toUtc ? endUtc : toUtc;
        return end > start ? end - start : TimeSpan.Zero;
    }

    /// <summary>Compact duration: 35s, 12m 40s, 2h 05m, 1d 2h 05m.</summary>
    public static string FormatDuration(TimeSpan d)
    {
        if (d < TimeSpan.Zero) d = TimeSpan.Zero;
        if (d.TotalMinutes < 1) return $"{d.Seconds}s";
        if (d.TotalHours < 1) return $"{d.Minutes}m {d.Seconds:00}s";
        if (d.TotalDays < 1) return $"{d.Hours}h {d.Minutes:00}m";
        return $"{(int)d.TotalDays}d {d.Hours}h {d.Minutes:00}m";
    }

    /// <summary>Hours for the charts: 0h 00m, 3h 40m, 18h 30m.</summary>
    public static string FormatHours(TimeSpan d) => $"{(int)d.TotalHours}h {d.Minutes:00}m";

    /// <summary>Midnight at the start of <paramref name="day"/> in the server's local time zone, as UTC.</summary>
    public static DateTime LocalDayStartUtc(DateOnly day)
    {
        var local = DateTime.SpecifyKind(day.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
        var tz = TimeZoneInfo.Local;
        if (tz.IsInvalidTime(local)) local = local.AddHours(1); // midnight skipped by a DST change
        return TimeZoneInfo.ConvertTimeToUtc(local, tz);
    }

    public static DateTime ToLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), TimeZoneInfo.Local);
}
