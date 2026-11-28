using System.Text.Json;

namespace MindMapAI.Services;

public record SupportedLanguage(string Code, string Name, string NativeName, string SpeechLang);

/// <summary>
/// Loads and serves multi-language UI and clinical baseline translations across 6 languages.
/// </summary>
public class TranslationService
{
    public const string DefaultLang = "en";
    public static readonly string[] SupportedCodes = ["en", "hi", "pa", "te", "mr", "ml"];

    private readonly string _rawJson;
    private readonly List<SupportedLanguage> _languages = new();
    private readonly Dictionary<string, Dictionary<string, string>> _ui = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, Dictionary<string, string>> _questions = new();
    private readonly Dictionary<int, Dictionary<string, string>> _answers = new();
    private readonly Dictionary<string, Dictionary<string, Dictionary<string, string>>> _categories = new(StringComparer.OrdinalIgnoreCase);

    public TranslationService(IWebHostEnvironment env)
    {
        string path = Path.Combine(env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot"), "data", "translations.json");
        _rawJson = File.Exists(path) ? File.ReadAllText(path) : "{}";
        Parse(_rawJson);
    }

    public IReadOnlyList<SupportedLanguage> Languages => _languages;
    public string GetRawJson() => _rawJson;

    public static string NormalizeLang(string? lang)
    {
        if (string.IsNullOrWhiteSpace(lang)) return DefaultLang;
        string code = lang.Trim().ToLowerInvariant();
        return SupportedCodes.Contains(code) ? code : DefaultLang;
    }

    public string GetLanguageInstructionName(string? lang) => NormalizeLang(lang) switch
    {
        "hi" => "Hindi (हिन्दी, Devanagari script)",
        "pa" => "Punjabi (ਪੰਜਾਬੀ, Gurmukhi script)",
        "te" => "Telugu (తెలుగు, Telugu script)",
        "mr" => "Marathi (मराठी, Devanagari script)",
        "ml" => "Malayalam (മലയാളം, Malayalam script)",
        _    => "English"
    };

    public string T(string? lang, string key, string fallback = "")
    {
        string code = NormalizeLang(lang);
        if (_ui.TryGetValue(code, out var dict) && dict.TryGetValue(key, out var val))
            return val;
        if (_ui.TryGetValue(DefaultLang, out var enDict) && enDict.TryGetValue(key, out var enVal))
            return enVal;
        return fallback;
    }

    public string GetQuestionText(int id, string? lang, string fallback)
    {
        string code = NormalizeLang(lang);
        if (_questions.TryGetValue(id, out var map))
        {
            if (map.TryGetValue(code, out var text) && !string.IsNullOrWhiteSpace(text)) return text;
            if (map.TryGetValue(DefaultLang, out var enText)) return enText;
        }
        return fallback;
    }

    public string[] GetAnswerLabels(string? lang)
    {
        string code = NormalizeLang(lang);
        var result = new string[4];
        string[] defaults = ["Not at all", "Several days", "More than half the days", "Nearly every day"];
        for (int i = 0; i < 4; i++)
        {
            if (_answers.TryGetValue(i, out var map) && map.TryGetValue(code, out var text))
                result[i] = text;
            else
                result[i] = defaults[i];
        }
        return result;
    }

    public string GetCategoryField(string catKey, string field, string? lang, string fallback)
    {
        string code = NormalizeLang(lang);
        if (_categories.TryGetValue(catKey, out var fields) &&
            fields.TryGetValue(field, out var map))
        {
            if (map.TryGetValue(code, out var val)) return val;
            if (map.TryGetValue(DefaultLang, out var enVal)) return enVal;
        }
        return fallback;
    }

    private void Parse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (root.TryGetProperty("languages", out var langsEl) && langsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in langsEl.EnumerateArray())
                {
                    _languages.Add(new SupportedLanguage(
                        item.GetProperty("code").GetString() ?? "en",
                        item.GetProperty("name").GetString() ?? "English",
                        item.GetProperty("nativeName").GetString() ?? "English",
                        item.GetProperty("speechLang").GetString() ?? "en-IN"
                    ));
                }
            }

            if (root.TryGetProperty("ui", out var uiEl))
            {
                foreach (var langProp in uiEl.EnumerateObject())
                {
                    var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var kv in langProp.Value.EnumerateObject())
                        dict[kv.Name] = kv.Value.GetString() ?? "";
                    _ui[langProp.Name] = dict;
                }
            }

            if (root.TryGetProperty("questions", out var qEl))
            {
                foreach (var qProp in qEl.EnumerateObject())
                {
                    if (!int.TryParse(qProp.Name, out int qId)) continue;
                    var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var kv in qProp.Value.EnumerateObject())
                        map[kv.Name] = kv.Value.GetString() ?? "";
                    _questions[qId] = map;
                }
            }

            if (root.TryGetProperty("answers", out var aEl))
            {
                foreach (var aProp in aEl.EnumerateObject())
                {
                    if (!int.TryParse(aProp.Name, out int idx)) continue;
                    var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var kv in aProp.Value.EnumerateObject())
                        map[kv.Name] = kv.Value.GetString() ?? "";
                    _answers[idx] = map;
                }
            }

            if (root.TryGetProperty("categories", out var cEl))
            {
                foreach (var catProp in cEl.EnumerateObject())
                {
                    var fields = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
                    foreach (var fProp in catProp.Value.EnumerateObject())
                    {
                        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        foreach (var kv in fProp.Value.EnumerateObject())
                            map[kv.Name] = kv.Value.GetString() ?? "";
                        fields[fProp.Name] = map;
                    }
                    _categories[catProp.Name] = fields;
                }
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[TranslationService] Failed to parse translations.json: {ex.Message}");
        }
    }
}
