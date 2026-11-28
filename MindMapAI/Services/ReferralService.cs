using System.Text.Json;
using System.Text.Json.Serialization;
using MindMapAI.Models;

namespace MindMapAI.Services;

/// <summary>
/// Manages consent-based user support referrals shared with Counselors.
/// </summary>
public class ReferralService
{
    private readonly string _filePath;
    private readonly object _lock = new();
    private static readonly JsonSerializerOptions Opts = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public ReferralService() : this(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MindMapAI"))
    { }

    private ReferralService(string folder)
    {
        Directory.CreateDirectory(folder);
        _filePath = Path.Combine(folder, "referrals.json");
    }

    public static ReferralService CreateForTesting(string folder) => new(folder);

    public List<CounselorReferral> GetAll()
    {
        lock (_lock)
        {
            return LoadUnsafe().OrderByDescending(r => r.RequestedAt).ToList();
        }
    }

    public List<CounselorReferral> GetByUser(Guid userId)
    {
        lock (_lock)
        {
            return LoadUnsafe()
                .Where(r => r.UserId == userId)
                .OrderByDescending(r => r.RequestedAt)
                .ToList();
        }
    }

    public void Create(CounselorReferral referral)
    {
        lock (_lock)
        {
            var list = LoadUnsafe();
            list.Add(referral);
            WriteUnsafe(list);
        }
    }

    public bool Respond(Guid referralId, string counselorName, string counselorNote, string status)
    {
        lock (_lock)
        {
            var list = LoadUnsafe();
            var item = list.FirstOrDefault(r => r.Id == referralId);
            if (item == null) return false;

            item.CounselorName = counselorName;
            item.CounselorNote = counselorNote.Trim();
            item.Status = string.IsNullOrWhiteSpace(status) ? "Responded" : status;
            item.RespondedAt = DateTime.Now;
            WriteUnsafe(list);
            return true;
        }
    }

    private List<CounselorReferral> LoadUnsafe()
    {
        try
        {
            if (!File.Exists(_filePath)) return new();
            var json = File.ReadAllText(_filePath);
            return JsonSerializer.Deserialize<List<CounselorReferral>>(json, Opts) ?? new();
        }
        catch { return new(); }
    }

    private void WriteUnsafe(List<CounselorReferral> list)
    {
        try
        {
            var dir = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(_filePath, JsonSerializer.Serialize(list, Opts));
        }
        catch { }
    }
}
