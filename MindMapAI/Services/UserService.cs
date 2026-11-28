using System.Security.Cryptography;
using System.Text.Json;
using MindMapAI.Models;

namespace MindMapAI.Services;

/// <summary>
/// Manages local user accounts with PBKDF2-SHA256 salted password hashes.
/// </summary>
public class UserService
{
    private readonly string _filePath;
    private readonly object _lock = new();

    private static readonly JsonSerializerOptions Opts = new() { WriteIndented = true };

    public UserService() : this(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MindMapAI"))
    { }

    private UserService(string folder)
    {
        Directory.CreateDirectory(folder);
        _filePath = Path.Combine(folder, "users.json");
        EnsureSeeded();
    }

    public static UserService CreateForTesting(string folder) => new(folder);

    public List<AppUser> GetAll()
    {
        lock (_lock)
        {
            return LoadUnsafe();
        }
    }

    public AppUser? FindByEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email)) return null;
        string normalized = email.Trim().ToLowerInvariant();
        lock (_lock)
        {
            return LoadUnsafe().FirstOrDefault(u => u.Email.Equals(normalized, StringComparison.OrdinalIgnoreCase));
        }
    }

    public AppUser? FindById(Guid id)
    {
        lock (_lock)
        {
            return LoadUnsafe().FirstOrDefault(u => u.Id == id);
        }
    }

    public (bool Success, string? Error, AppUser? User) Register(
        string fullName,
        string email,
        string password,
        string accountType = AppRoles.User)
    {
        string normalized = email.Trim().ToLowerInvariant();
        // Only User or Counselor can be requested on public sign-up; Admin cannot.
        string requestedRole = string.Equals(accountType, AppRoles.Counselor, StringComparison.OrdinalIgnoreCase)
            ? AppRoles.Counselor
            : AppRoles.User;
        bool activeImmediately = requestedRole == AppRoles.User;

        lock (_lock)
        {
            var users = LoadUnsafe();
            if (users.Any(u => u.Email.Equals(normalized, StringComparison.OrdinalIgnoreCase)))
                return (false, "An account with this email already exists.", null);

            var user = new AppUser
            {
                FullName = fullName.Trim(),
                Email = normalized,
                PasswordHash = HashPassword(password),
                Role = requestedRole,
                IsActive = activeImmediately,
                CreatedAt = DateTime.Now
            };
            users.Add(user);
            WriteUnsafe(users);
            return (true, null, user);
        }
    }

    public (bool Success, string? Error, AppUser? User) CreateCounselorByAdmin(
        string fullName,
        string email,
        string password)
    {
        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            return (false, "All fields are required to create a counselor account.", null);

        if (password.Length < 6)
            return (false, "Password must be at least 6 characters.", null);

        string normalized = email.Trim().ToLowerInvariant();
        lock (_lock)
        {
            var users = LoadUnsafe();
            if (users.Any(u => u.Email.Equals(normalized, StringComparison.OrdinalIgnoreCase)))
                return (false, "An account with this email already exists.", null);

            var counselor = new AppUser
            {
                FullName = fullName.Trim(),
                Email = normalized,
                PasswordHash = HashPassword(password),
                Role = AppRoles.Counselor,
                IsActive = true,
                CreatedAt = DateTime.Now
            };
            users.Add(counselor);
            WriteUnsafe(users);
            return (true, null, counselor);
        }
    }

    public (bool Success, string? Error, AppUser? User) ValidateLogin(string email, string password)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            return (false, "Email and password are required.", null);

        string normalized = email.Trim().ToLowerInvariant();
        lock (_lock)
        {
            var user = LoadUnsafe().FirstOrDefault(u => u.Email.Equals(normalized, StringComparison.OrdinalIgnoreCase));
            if (user == null || !VerifyPassword(password, user.PasswordHash))
                return (false, "Invalid email or password.", null);

            if (!user.IsActive)
            {
                string msg = user.Role == AppRoles.Counselor
                    ? "Your Counselor account is waiting for Admin approval (or has been deactivated)."
                    : "This account has been deactivated by an administrator.";
                return (false, msg, null);
            }

            return (true, null, user);
        }
    }

    public bool UpdateRole(Guid userId, string newRole)
    {
        if (!AppRoles.All.Contains(newRole)) return false;
        lock (_lock)
        {
            var users = LoadUnsafe();
            var user = users.FirstOrDefault(u => u.Id == userId);
            if (user == null) return false;
            user.Role = newRole;
            WriteUnsafe(users);
            return true;
        }
    }

    public bool ToggleActive(Guid userId)
    {
        lock (_lock)
        {
            var users = LoadUnsafe();
            var user = users.FirstOrDefault(u => u.Id == userId);
            if (user == null) return false;
            user.IsActive = !user.IsActive;
            WriteUnsafe(users);
            return true;
        }
    }

    public bool DeleteUser(Guid userId)
    {
        lock (_lock)
        {
            var users = LoadUnsafe();
            int removed = users.RemoveAll(u => u.Id == userId);
            if (removed == 0) return false;
            WriteUnsafe(users);
            return true;
        }
    }

    private void EnsureSeeded()
    {
        lock (_lock)
        {
            if (File.Exists(_filePath))
            {
                var existing = LoadUnsafe();
                if (existing.Count > 0) return;
            }

            var seeded = new List<AppUser>
            {
                new()
                {
                    FullName = "System Administrator",
                    Email = "admin@mindmapai.local",
                    PasswordHash = HashPassword("Admin@123"),
                    Role = AppRoles.Admin,
                    IsActive = true
                },
                new()
                {
                    FullName = "Dr. Meera (Counselor)",
                    Email = "counselor@mindmapai.local",
                    PasswordHash = HashPassword("Counselor@123"),
                    Role = AppRoles.Counselor,
                    IsActive = true
                },
                new()
                {
                    FullName = "Demo Student",
                    Email = "student@mindmapai.local",
                    PasswordHash = HashPassword("Student@123"),
                    Role = AppRoles.User,
                    IsActive = true
                }
            };
            WriteUnsafe(seeded);
        }
    }

    private List<AppUser> LoadUnsafe()
    {
        try
        {
            if (!File.Exists(_filePath)) return new();
            var json = File.ReadAllText(_filePath);
            return JsonSerializer.Deserialize<List<AppUser>>(json, Opts) ?? new();
        }
        catch { return new(); }
    }

    private void WriteUnsafe(List<AppUser> users)
    {
        try
        {
            var dir = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(_filePath, JsonSerializer.Serialize(users, Opts));
        }
        catch { }
    }

    private static string HashPassword(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
        return $"{Convert.ToBase64String(salt)}:{Convert.ToBase64String(hash)}";
    }

    private static bool VerifyPassword(string password, string stored)
    {
        var parts = stored.Split(':');
        if (parts.Length != 2) return false;
        try
        {
            byte[] salt = Convert.FromBase64String(parts[0]);
            byte[] expected = Convert.FromBase64String(parts[1]);
            byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
            return CryptographicOperations.FixedTimeEquals(expected, actual);
        }
        catch { return false; }
    }
}
