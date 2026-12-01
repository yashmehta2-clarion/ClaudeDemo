using UserManagement.Web.ViewModels;

namespace UserManagement.Web.Services;

public interface ILoginSessionService
{
    /// <summary>Records a sign-in and returns the id to store in the auth cookie.</summary>
    Task<Guid> StartAsync(int userId, string? ipAddress, CancellationToken ct = default);

    /// <summary>Marks the session as signed out. Unknown ids are ignored.</summary>
    Task EndAsync(Guid sessionId, CancellationToken ct = default);

    /// <summary>Records activity for the session, at most about once a minute.</summary>
    Task TouchAsync(Guid sessionId, CancellationToken ct = default);

    /// <summary>The grid page plus both charts for the Login Statistics screen.</summary>
    Task<LoginStatsViewModel> GetStatsAsync(LoginStatsQuery query, Guid? currentSessionId, CancellationToken ct = default);
}
