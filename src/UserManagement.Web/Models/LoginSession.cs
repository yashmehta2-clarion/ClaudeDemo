using System.ComponentModel.DataAnnotations;

namespace UserManagement.Web.Models;

/// <summary>
/// One sign-in of a user, from login to logout. A row is written when the user signs in,
/// <see cref="LastActivityUtc"/> is refreshed while they use the site, and <see cref="LogoutAtUtc"/>
/// is set when they sign out. Rows are cascade-deleted with the user.
/// </summary>
public class LoginSession
{
    public int Id { get; set; }

    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;

    public DateTime LoginAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Last request seen for this session (updated at most once a minute).</summary>
    public DateTime LastActivityUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Set when the user signs out; null while the session is open or if it simply expired.</summary>
    public DateTime? LogoutAtUtc { get; set; }

    [MaxLength(45)]
    public string? IpAddress { get; set; }

    [MaxLength(256)]
    public string? UserAgent { get; set; }
}

public enum LoginSessionStatus
{
    Active,
    LoggedOut,
    Expired
}
