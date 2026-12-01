using System.ComponentModel.DataAnnotations;

namespace UserManagement.Web.Models;

/// <summary>One sign-in of a user, from login until sign-out (or until it expires unused).</summary>
public class LoginSession
{
    public int Id { get; set; }

    /// <summary>Stored in the auth cookie (claim <c>sid</c>) so later requests and the sign-out can find this row.</summary>
    public Guid SessionId { get; set; }

    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;

    public DateTime LoginAtUtc { get; set; }

    /// <summary>Last request seen with this session, updated at most about once a minute.</summary>
    public DateTime LastActivityUtc { get; set; }

    /// <summary>Set when the user presses Sign out; null while active or expired.</summary>
    public DateTime? LogoutAtUtc { get; set; }

    [MaxLength(45)]
    public string? IpAddress { get; set; }
}
