using System.Text.Json;
using MindMapAI.Models;

namespace MindMapAI.Services;

/// <summary>
/// Manages mental health support helplines shown on the Resources page and editable by Admin.
/// </summary>
public class ResourceService
{
    private readonly string _filePath;
    private readonly object _lock = new();
    private static readonly JsonSerializerOptions Opts = new() { WriteIndented = true };

    public ResourceService() : this(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MindMapAI"))
    { }

    private ResourceService(string folder)
    {
        Directory.CreateDirectory(folder);
        _filePath = Path.Combine(folder, "resources.json");
        EnsureSeeded();
    }

    public static ResourceService CreateForTesting(string folder) => new(folder);

    public List<SupportResource> GetAll()
    {
        lock (_lock)
        {
            return LoadUnsafe();
        }
    }

    public void Add(SupportResource resource)
    {
        lock (_lock)
        {
            var items = LoadUnsafe();
            items.Add(resource);
            WriteUnsafe(items);
        }
    }

    public void Delete(Guid id)
    {
        lock (_lock)
        {
            var items = LoadUnsafe().Where(r => r.Id != id).ToList();
            WriteUnsafe(items);
        }
    }

    private void EnsureSeeded()
    {
        lock (_lock)
        {
            if (File.Exists(_filePath) && LoadUnsafe().Count > 0) return;

            var seeded = new List<SupportResource>
            {
                new() { Name = "Tele-MANAS (Govt of India)", Contact = "14416 / 1800 891 4416", Description = "National Tele Mental Health Programme. Free, 24/7 mental health counseling in 20+ Indian languages.", Country = "🇮🇳 India (Govt 24/7)", IsFeatured = true },
                new() { Name = "iCall (TISS)", Contact = "9152987821", Description = "Free psychosocial helpline. Mon–Sat, 8am–10pm IST. Professional psychological support.", Country = "🇮🇳 India" },
                new() { Name = "AASRA", Contact = "9820466627", Description = "24/7 helpline for emotional crisis, distress and suicide prevention.", Country = "🇮🇳 India" },
                new() { Name = "Vandrevala Foundation", Contact = "1860-2662-345", Description = "24/7 mental health support helpline.", Country = "🇮🇳 India" },
                new() { Name = "988 Suicide & Crisis Lifeline", Contact = "Call or text 988", Description = "Free, confidential support, available 24/7.", Country = "🇺🇸 United States" },
                new() { Name = "Samaritans", Contact = "116 123", Description = "Free listening service, available 24 hours a day.", Country = "🇬🇧 UK & Ireland" },
                new() { Name = "Find A Helpline", Contact = "findahelpline.com", Description = "Searchable directory of verified helplines worldwide.", Country = "🌍 Global" },
            };
            WriteUnsafe(seeded);
        }
    }

    private List<SupportResource> LoadUnsafe()
    {
        try
        {
            if (!File.Exists(_filePath)) return new();
            var json = File.ReadAllText(_filePath);
            return JsonSerializer.Deserialize<List<SupportResource>>(json, Opts) ?? new();
        }
        catch { return new(); }
    }

    private void WriteUnsafe(List<SupportResource> items)
    {
        try
        {
            var dir = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(_filePath, JsonSerializer.Serialize(items, Opts));
        }
        catch { }
    }
}
