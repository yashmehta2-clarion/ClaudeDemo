using Microsoft.EntityFrameworkCore;
using UserManagement.Web.Data;
using UserManagement.Web.Models;
using UserManagement.Web.ViewModels;

namespace UserManagement.Web.Services;

public class LoginSessionService(AppDbContext db, TimeProvider clock) : ILoginSessionService
{
    private static readonly TimeSpan TouchInterval = TimeSpan.FromMinutes(1);

    private DateTime UtcNow => clock.GetUtcNow().UtcDateTime;

    public async Task<int> StartAsync(int userId, string? ipAddress, string? userAgent, CancellationToken ct = default)
    {
        var now = UtcNow;
        var session = new LoginSession
        {
            UserId = userId,
            LoginAtUtc = now,
            LastActivityUtc = now,
            IpAddress = Truncate(ipAddress, 45),
            UserAgent = Truncate(userAgent, 256)
        };
        db.LoginSessions.Add(session);
        await db.SaveChangesAsync(ct);
        return session.Id;
    }

    public async Task EndAsync(int sessionId, CancellationToken ct = default)
    {
        var session = await db.LoginSessions.FirstOrDefaultAsync(s => s.Id == sessionId, ct);
        if (session is null || session.LogoutAtUtc is not null) return;

        var now = UtcNow;
        session.LogoutAtUtc = now;
        session.LastActivityUtc = now;
        await db.SaveChangesAsync(ct);
    }

    public async Task TouchAsync(int sessionId, CancellationToken ct = default)
    {
        var threshold = UtcNow - TouchInterval;
        var session = await db.LoginSessions.FirstOrDefaultAsync(
            s => s.Id == sessionId && s.LogoutAtUtc == null && s.LastActivityUtc < threshold, ct);
        if (session is null) return;

        session.LastActivityUtc = UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task<(IReadOnlyList<LoginStatRow> Items, int TotalCount)> QueryAsync(LoginStatsQuery query, CancellationToken ct = default)
    {
        var now = UtcNow;
        // A session with no sign-out and no activity for longer than the cookie lifetime can no longer be in use.
        var expiredBefore = now - AuthCookieHelper.CookieLifetime;

        IQueryable<LoginSession> sessions = db.LoginSessions.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            // Case-insensitive regardless of database collation.
            var term = query.Search.Trim().ToLower();
            sessions = sessions.Where(s =>
                s.User.FirstName.ToLower().Contains(term) ||
                s.User.LastName.ToLower().Contains(term) ||
                s.User.Email.Contains(term) ||
                (s.User.FirstName + " " + s.User.LastName).ToLower().Contains(term));
        }

        sessions = query.Status switch
        {
            LoginSessionStatus.LoggedOut => sessions.Where(s => s.LogoutAtUtc != null),
            LoginSessionStatus.Expired => sessions.Where(s => s.LogoutAtUtc == null && s.LastActivityUtc < expiredBefore),
            LoginSessionStatus.Active => sessions.Where(s => s.LogoutAtUtc == null && s.LastActivityUtc >= expiredBefore),
            _ => sessions
        };

        // Date filters are whole days in the server's local time zone, like the dates shown in the grid.
        if (query.From is { } from)
        {
            var fromUtc = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).ToUniversalTime();
            sessions = sessions.Where(s => s.LoginAtUtc >= fromUtc);
        }
        if (query.To is { } to)
        {
            var toUtc = to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).ToUniversalTime();
            sessions = sessions.Where(s => s.LoginAtUtc < toUtc);
        }

        var desc = query.Descending;
        sessions = query.SortBy switch
        {
            LoginStatsSortColumns.Name => desc
                ? sessions.OrderByDescending(s => s.User.FirstName).ThenByDescending(s => s.User.LastName).ThenByDescending(s => s.LoginAtUtc)
                : sessions.OrderBy(s => s.User.FirstName).ThenBy(s => s.User.LastName).ThenByDescending(s => s.LoginAtUtc),
            LoginStatsSortColumns.Email => desc
                ? sessions.OrderByDescending(s => s.User.Email).ThenByDescending(s => s.LoginAtUtc)
                : sessions.OrderBy(s => s.User.Email).ThenByDescending(s => s.LoginAtUtc),
            LoginStatsSortColumns.Logout => desc
                ? sessions.OrderByDescending(s => s.LogoutAtUtc ?? s.LastActivityUtc)
                : sessions.OrderBy(s => s.LogoutAtUtc ?? s.LastActivityUtc),
            _ => desc ? sessions.OrderByDescending(s => s.LoginAtUtc).ThenByDescending(s => s.Id) : sessions.OrderBy(s => s.LoginAtUtc).ThenBy(s => s.Id),
        };

        var total = await sessions.CountAsync(ct);
        var page = await sessions
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(s => new
            {
                s.Id, s.User.FirstName, s.User.LastName, s.User.Email, s.User.Role,
                s.LoginAtUtc, s.LastActivityUtc, s.LogoutAtUtc, s.IpAddress, s.UserAgent
            })
            .ToListAsync(ct);

        var items = page.Select(s =>
        {
            var status = s.LogoutAtUtc is not null ? LoginSessionStatus.LoggedOut
                : s.LastActivityUtc < expiredBefore ? LoginSessionStatus.Expired
                : LoginSessionStatus.Active;
            DateTime? ended = status switch
            {
                LoginSessionStatus.LoggedOut => s.LogoutAtUtc,
                LoginSessionStatus.Expired => s.LastActivityUtc,
                _ => null
            };
            return new LoginStatRow
            {
                SessionId = s.Id,
                FullName = $"{s.FirstName} {s.LastName}",
                Email = s.Email,
                Role = s.Role,
                LoginAtUtc = s.LoginAtUtc,
                EndedAtUtc = ended,
                Status = status,
                Duration = (ended ?? now) - s.LoginAtUtc,
                IpAddress = s.IpAddress,
                UserAgent = s.UserAgent
            };
        }).ToList();

        return (items, total);
    }

    private static string? Truncate(string? value, int max) =>
        string.IsNullOrEmpty(value) ? null : value.Length <= max ? value : value[..max];
}
