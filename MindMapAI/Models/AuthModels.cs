using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

namespace MindMapAI.Models;

public static class ClaimsPrincipalExtensions
{
    public static Guid? GetUserId(this ClaimsPrincipal? user)
    {
        var raw = user?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.TryParse(raw, out var id) ? id : null;
    }
}

public static class AppRoles
{
    public const string User      = "User";
    public const string Counselor = "Counselor";
    public const string Admin     = "Admin";

    public static readonly string[] All = [User, Counselor, Admin];
}

public class AppUser
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Role { get; set; } = AppRoles.User;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class LoginViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    public string? ReturnUrl { get; set; }
}

public class RegisterViewModel
{
    [Required, MinLength(2), MaxLength(80)]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(120)]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(6), MaxLength(100), DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    [Display(Name = "Confirm Password")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Account Type")]
    public string AccountType { get; set; } = AppRoles.User;
}

public class SupportResource
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(80)]
    public string Contact { get; set; } = string.Empty;

    [Required, MaxLength(300)]
    public string Description { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string Country { get; set; } = "🇮🇳 India";

    public bool IsFeatured { get; set; }
}

public class CounselorReferral
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string UserDisplayName { get; set; } = string.Empty;
    public string UserEmail { get; set; } = string.Empty;
    public Guid SessionId { get; set; }
    public DateTime RequestedAt { get; set; } = DateTime.Now;
    public SeverityLevel OverallSeverity { get; set; }
    public double OverallPercentage { get; set; }
    public bool SafetyFlagTriggered { get; set; }
    public List<CategoryResult> Categories { get; set; } = new();
    public string? UserNote { get; set; }
    public string Status { get; set; } = "Pending"; // Pending | Reviewed | Responded
    public string? CounselorName { get; set; }
    public string? CounselorNote { get; set; }
    public DateTime? RespondedAt { get; set; }
}

public class AdminDashboardViewModel
{
    public int TotalUsers { get; set; }
    public int TotalAssessments { get; set; }
    public int SafetyFlagCount { get; set; }
    public int PendingReferrals { get; set; }
    public Dictionary<SeverityLevel, int> SeverityBreakdown { get; set; } = new();
    public List<AppUser> Users { get; set; } = new();
    public List<SupportResource> Resources { get; set; } = new();
}
