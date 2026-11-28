using System.Text.Json;
using System.Text.Json.Serialization;
using MindMapAI.Models;

namespace MindMapAI.Services;

/// <summary>
/// Persists assessment history as JSON in the user's LocalAppData folder.
/// </summary>
public class HistoryService
{
    private readonly string _folder;
    private readonly string _filePath;

    private static readonly JsonSerializerOptions Opts = new()
    {
        WriteIndented = true,
        Converters    = { new JsonStringEnumConverter() }
    };

    private readonly object _lock = new();

    public HistoryService() : this(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MindMapAI"))
    { }

    private HistoryService(string folder)
    {
        _folder = folder;
        _filePath = Path.Combine(folder, "history.json");
    }

    public static HistoryService CreateForTesting(string folder) => new(folder);

    public List<HistorySession> Load()
    {
        lock (_lock)
        {
            return LoadUnsafe();
        }
    }

    public List<HistorySession> LoadForUser(Guid? userId)
    {
        lock (_lock)
        {
            return LoadUnsafe().Where(h => h.UserId == userId).ToList();
        }
    }

    public void Save(HistorySession session)
    {
        lock (_lock)
        {
            var history = LoadUnsafe();
            history.Add(session);
            WriteUnsafe(history);
        }
    }

    public void Delete(Guid id)
    {
        lock (_lock)
        {
            var history = LoadUnsafe().Where(h => h.Id != id).ToList();
            WriteUnsafe(history);
        }
    }

    public void DeleteForUser(Guid id, Guid? userId)
    {
        lock (_lock)
        {
            var history = LoadUnsafe().Where(h => !(h.Id == id && h.UserId == userId)).ToList();
            WriteUnsafe(history);
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            try { File.Delete(_filePath); } catch { }
        }
    }

    public void ClearForUser(Guid? userId)
    {
        lock (_lock)
        {
            var remaining = LoadUnsafe().Where(h => h.UserId != userId).ToList();
            WriteUnsafe(remaining);
        }
    }

    private List<HistorySession> LoadUnsafe()
    {
        try
        {
            if (!File.Exists(_filePath)) return new();
            var json = File.ReadAllText(_filePath);
            return JsonSerializer.Deserialize<List<HistorySession>>(json, Opts) ?? new();
        }
        catch { return new(); }
    }

    private void WriteUnsafe(List<HistorySession> sessions)
    {
        try
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(_filePath, JsonSerializer.Serialize(sessions, Opts));
        }
        catch { }
    }
}
