using Microsoft.EntityFrameworkCore;
using UserManagement.Web.Data;
using UserManagement.Web.Models;
using UserManagement.Web.ViewModels;

namespace UserManagement.Web.Services;

public class LoginSessionService(AppDbContext db, TimeProvider clock) : ILoginSessionService
{
    private static readonly TimeSpan TouchInterval = TimeSpan.FromMinutes(1);
    private const int MaxBarUsers = 10;
    private const int MaxBarDays = 62;
    private const int PieTopUsers = 5;

    private DateTime NowUtc => clock.GetUtcNow().UtcDateTime;

    public async Task<Guid> StartAsync(int userId, string? ipAddress, CancellationToken ct = default)
    {
        var now = NowUtc;
        var session = new LoginSession
        {
            SessionId = Guid.NewGuid(), UserId = userId, LoginAtUtc = now, LastActivityUtc = now,
            IpAddress = ipAddress is { Length: > 45 } ? ipAddress[..45] : ipAddress
        };
        db.LoginSessions.Add(session);
        await db.SaveChangesAsync(ct);
        return session.SessionId;
    }

    public async Task EndAsync(Guid sessionId, CancellationToken ct = default)
    {
        var session = await db.LoginSessions.FirstOrDefaultAsync(s => s.SessionId == sessionId, ct);
        if (session is null || session.LogoutAtUtc is not null) return;
        session.LogoutAtUtc = session.LastActivityUtc = NowUtc;
        await db.SaveChangesAsync(ct);
    }

    public async Task TouchAsync(Guid sessionId, CancellationToken ct = default)
    {
        var now = NowUtc;
        var session = await db.LoginSessions.FirstOrDefaultAsync(s => s.SessionId == sessionId, ct);
        if (session is null || session.LogoutAtUtc is not null || now - session.LastActivityUtc < TouchInterval) return;
        session.LastActivityUtc = now;
        await db.SaveChangesAsync(ct);
    }

    public async Task<LoginStatsViewModel> GetStatsAsync(LoginStatsQuery query, Guid? currentSessionId, CancellationToken ct = default)
    {
        var now = NowUtc;
        var today = DateOnly.FromDateTime(LoginSessionRules.ToLocal(now));
        var rangeFrom = query.From;
        var rangeTo = query.To;
        if (rangeFrom > rangeTo) (rangeFrom, rangeTo) = (rangeTo, rangeFrom); // reversed dates are swapped

        var (rows, total) = await QueryGridAsync(query, rangeFrom, rangeTo, now, ct);
        var lastPage = Math.Max(1, (int)Math.Ceiling(total / (double)query.PageSize));
        if (query.Page > lastPage)
        {
            query.Page = lastPage;
            (rows, total) = await QueryGridAsync(query, rangeFrom, rangeTo, now, ct);
        }

        var users = await db.Users.AsNoTracking()
            .OrderBy(u => u.FirstName).ThenBy(u => u.LastName)
            .Select(u => new { u.Id, Name = u.FirstName + " " + u.LastName })
            .ToListAsync(ct);

        // Charts: with neither date set, the last 7 days (today and the 6 before).
        var chartTo = rangeTo ?? today;
        var chartFrom = rangeFrom ?? chartTo.AddDays(-6);
        if (chartFrom > chartTo) chartFrom = chartTo;
        var selected = query.UserId is { } uid ? users.FirstOrDefault(u => u.Id == uid) : null;

        var bar = await BuildBarAsync(query.UserId, selected is not null, chartFrom, chartTo, today, now, ct);
        var pie = await BuildPieAsync(today, now, ct);

        return new LoginStatsViewModel
        {
            Query = query, Rows = rows, TotalCount = total,
            UserOptions = users.Select(u => (u.Id, u.Name)).ToList(),
            CurrentSessionId = currentSessionId,
            ChartFrom = bar.From, ChartTo = chartTo,
            SelectedUserName = selected?.Name,
            AsOfLocal = LoginSessionRules.ToLocal(now),
            BarUsers = bar.Users, MoreUsers = bar.More, BarDays = bar.Days,
            PieSlices = pie.Slices, PieTotal = pie.Total, PieUserCount = pie.UserCount
        };
    }

    private async Task<(IReadOnlyList<LoginSessionRow> Rows, int Total)> QueryGridAsync(
        LoginStatsQuery q, DateOnly? from, DateOnly? to, DateTime now, CancellationToken ct)
    {
        IQueryable<LoginSession> sessions = db.LoginSessions.AsNoTracking();

        if (q.UserId is { } userId) sessions = sessions.Where(s => s.UserId == userId);
        if (from is { } f) { var fromUtc = LoginSessionRules.LocalDayStartUtc(f); sessions = sessions.Where(s => s.LoginAtUtc >= fromUtc); }
        if (to is { } t) { var toUtc = LoginSessionRules.LocalDayStartUtc(t.AddDays(1)); sessions = sessions.Where(s => s.LoginAtUtc < toUtc); }

        if (q.Status is { } status)
        {
            var cutoff = now - LoginSessionRules.ActiveWindow;
            sessions = status switch
            {
                LoginSessionStatus.LoggedOut => sessions.Where(s => s.LogoutAtUtc != null),
                LoginSessionStatus.Active => sessions.Where(s => s.LogoutAtUtc == null && s.LastActivityUtc >= cutoff),
                _ => sessions.Where(s => s.LogoutAtUtc == null && s.LastActivityUtc < cutoff)
            };
        }

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            // Case-insensitive regardless of database collation.
            var term = q.Search.Trim().ToLower();
            sessions = sessions.Where(s =>
                s.User.FirstName.ToLower().Contains(term) ||
                s.User.LastName.ToLower().Contains(term) ||
                s.User.Email.Contains(term) ||
                (s.User.FirstName + " " + s.User.LastName).ToLower().Contains(term));
        }

        var desc = q.Descending;
        sessions = q.SortBy switch
        {
            LoginStatsSortColumns.User => desc
                ? sessions.OrderByDescending(s => s.User.FirstName).ThenByDescending(s => s.User.LastName).ThenByDescending(s => s.LoginAtUtc)
                : sessions.OrderBy(s => s.User.FirstName).ThenBy(s => s.User.LastName).ThenByDescending(s => s.LoginAtUtc),
            LoginStatsSortColumns.Email => desc
                ? sessions.OrderByDescending(s => s.User.Email).ThenByDescending(s => s.LoginAtUtc)
                : sessions.OrderBy(s => s.User.Email).ThenByDescending(s => s.LoginAtUtc),
            LoginStatsSortColumns.Logout => desc
                ? sessions.OrderByDescending(s => s.LogoutAtUtc ?? s.LastActivityUtc)
                : sessions.OrderBy(s => s.LogoutAtUtc ?? s.LastActivityUtc),
            _ => desc ? sessions.OrderByDescending(s => s.LoginAtUtc) : sessions.OrderBy(s => s.LoginAtUtc),
        };

        var total = await sessions.CountAsync(ct);
        var page = await sessions.Skip((q.Page - 1) * q.PageSize).Take(q.PageSize)
            .Select(s => new
            {
                s.Id, s.SessionId, s.UserId, s.User.FirstName, s.User.LastName, s.User.Email, s.User.Role,
                s.LoginAtUtc, s.LastActivityUtc, s.LogoutAtUtc, s.IpAddress
            })
            .ToListAsync(ct);

        var rows = page.Select(s =>
        {
            var status = LoginSessionRules.StatusOf(s.LogoutAtUtc, s.LastActivityUtc, now);
            var end = LoginSessionRules.EndOf(s.LogoutAtUtc, s.LastActivityUtc, now);
            return new LoginSessionRow(
                s.Id, s.SessionId, s.UserId, s.FirstName + " " + s.LastName, s.Email, s.Role,
                LoginSessionRules.ToLocal(s.LoginAtUtc),
                status == LoginSessionStatus.Active ? null : LoginSessionRules.ToLocal(end),
                end - s.LoginAtUtc, status, s.IpAddress);
        }).ToList();
        return (rows, total);
    }

    private sealed record SessionSlice(int UserId, string Name, DateTime LoginAtUtc, DateTime EndUtc);

    /// <summary>Sessions that touch [fromUtc, toUtc), with their end time resolved against <paramref name="now"/>.</summary>
    private async Task<List<SessionSlice>> LoadOverlappingAsync(DateTime fromUtc, DateTime toUtc, int? userId, DateTime now, CancellationToken ct)
    {
        var query = db.LoginSessions.AsNoTracking()
            .Where(s => s.LoginAtUtc < toUtc && (s.LogoutAtUtc == null || s.LogoutAtUtc >= fromUtc));
        if (userId is { } id) query = query.Where(s => s.UserId == id);

        var raw = await query
            .Select(s => new { s.UserId, s.User.FirstName, s.User.LastName, s.LoginAtUtc, s.LastActivityUtc, s.LogoutAtUtc })
            .ToListAsync(ct);
        return raw.Select(s => new SessionSlice(
            s.UserId, s.FirstName + " " + s.LastName, s.LoginAtUtc,
            LoginSessionRules.EndOf(s.LogoutAtUtc, s.LastActivityUtc, now))).ToList();
    }

    private async Task<(DateOnly From, IReadOnlyList<UserHours> Users, int More, IReadOnlyList<DayHours> Days)> BuildBarAsync(
        int? userId, bool userPicked, DateOnly from, DateOnly to, DateOnly today, DateTime now, CancellationToken ct)
    {
        if (userPicked && to.DayNumber - from.DayNumber + 1 > MaxBarDays)
            from = to.AddDays(-(MaxBarDays - 1));

        var fromUtc = LoginSessionRules.LocalDayStartUtc(from);
        var toUtc = LoginSessionRules.LocalDayStartUtc(to.AddDays(1));
        var slices = await LoadOverlappingAsync(fromUtc, toUtc, userPicked ? userId : null, now, ct);

        if (userPicked)
        {
            var days = new List<DayHours>();
            for (var day = from; day <= to; day = day.AddDays(1))
            {
                var dayStart = LoginSessionRules.LocalDayStartUtc(day);
                var dayEnd = LoginSessionRules.LocalDayStartUtc(day.AddDays(1));
                var hours = slices.Aggregate(TimeSpan.Zero, (sum, s) => sum + LoginSessionRules.OverlapWithin(s.LoginAtUtc, s.EndUtc, dayStart, dayEnd));
                days.Add(new DayHours(day, hours, day == today)); // a day without logins stays in the chart as 0
            }
            return (from, [], 0, days);
        }

        var perUser = slices
            .GroupBy(s => (s.UserId, s.Name))
            .Select(g => new UserHours(g.Key.UserId, g.Key.Name,
                g.Aggregate(TimeSpan.Zero, (sum, s) => sum + LoginSessionRules.OverlapWithin(s.LoginAtUtc, s.EndUtc, fromUtc, toUtc))))
            .Where(u => u.Hours > TimeSpan.Zero)
            .OrderByDescending(u => u.Hours).ThenBy(u => u.Name)
            .ToList();
        return (from, perUser.Take(MaxBarUsers).ToList(), Math.Max(0, perUser.Count - MaxBarUsers), []);
    }

    private async Task<(IReadOnlyList<PieSlice> Slices, TimeSpan Total, int UserCount)> BuildPieAsync(DateOnly today, DateTime now, CancellationToken ct)
    {
        var dayStart = LoginSessionRules.LocalDayStartUtc(today);
        var dayEnd = LoginSessionRules.LocalDayStartUtc(today.AddDays(1));
        var slices = await LoadOverlappingAsync(dayStart, dayEnd, null, now, ct);

        var perUser = slices
            .GroupBy(s => (s.UserId, s.Name))
            .Select(g => new UserHours(g.Key.UserId, g.Key.Name,
                g.Aggregate(TimeSpan.Zero, (sum, s) => sum + LoginSessionRules.OverlapWithin(s.LoginAtUtc, s.EndUtc, dayStart, dayEnd))))
            .Where(u => u.Hours > TimeSpan.Zero)
            .OrderByDescending(u => u.Hours).ThenBy(u => u.Name)
            .ToList();

        return (BuildPieSlices(perUser), TimeSpan.FromTicks(perUser.Sum(u => u.Hours.Ticks)), perUser.Count);
    }

    /// <summary>Top five users get slices 1-5; every other user is folded into one grey "Others (n)" slice.</summary>
    public static IReadOnlyList<PieSlice> BuildPieSlices(IReadOnlyList<UserHours> orderedUsers)
    {
        var total = orderedUsers.Sum(u => u.Hours.TotalSeconds);
        if (total <= 0) return [];

        var slices = orderedUsers.Take(PieTopUsers)
            .Select((u, i) => new PieSlice(u.Name, u.UserId, u.Hours, u.Hours.TotalSeconds / total, i + 1))
            .ToList();
        var rest = orderedUsers.Skip(PieTopUsers).ToList();
        if (rest.Count > 0)
        {
            var restHours = TimeSpan.FromTicks(rest.Sum(u => u.Hours.Ticks));
            slices.Add(new PieSlice($"Others ({rest.Count})", null, restHours, restHours.TotalSeconds / total, 0));
        }
        return slices;
    }
}
