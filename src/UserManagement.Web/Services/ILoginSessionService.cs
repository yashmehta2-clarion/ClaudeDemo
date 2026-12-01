using UserManagement.Web.ViewModels;

namespace UserManagement.Web.Services;

public interface ILoginSessionService
{
    /// <summary>Records a sign-in and returns the new session id (stored as a claim in the auth cookie).</summary>
    Task<int> StartAsync(int userId, string? ipAddress, string? userAgent, CancellationToken ct = default);

    /// <summary>Marks the session as signed out. No-op if it is unknown or already ended.</summary>
    Task EndAsync(int sessionId, CancellationToken ct = default);

    /// <summary>Refreshes the session's last-activity time (throttled to once a minute).</summary>
    Task TouchAsync(int sessionId, CancellationToken ct = default);

    /// <summary>Filtered, sorted and paged login history for the Login Statistics grid.</summary>
    Task<(IReadOnlyList<LoginStatRow> Items, int TotalCount)> QueryAsync(LoginStatsQuery query, CancellationToken ct = default);
}
