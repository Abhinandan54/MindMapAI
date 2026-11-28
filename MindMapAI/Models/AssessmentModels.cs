using System.ComponentModel.DataAnnotations;

namespace MindMapAI.Models;

// ─── Enums ────────────────────────────────────────────────────────────────────

public enum SeverityLevel { Minimal, Mild, Moderate, ModeratelySevere, Severe }

public static class SeverityExtensions
{
    public static string Label(this SeverityLevel s) => s switch
    {
        SeverityLevel.Minimal          => "Minimal",
        SeverityLevel.Mild             => "Mild",
        SeverityLevel.Moderate         => "Moderate",
        SeverityLevel.ModeratelySevere => "Moderately Severe",
        SeverityLevel.Severe           => "Severe",
        _                              => "Unknown"
    };

    public static string BadgeClass(this SeverityLevel s) => s switch
    {
        SeverityLevel.Minimal          => "badge-minimal",
        SeverityLevel.Mild             => "badge-mild",
        SeverityLevel.Moderate         => "badge-moderate",
        SeverityLevel.ModeratelySevere => "badge-mod-severe",
        SeverityLevel.Severe           => "badge-severe",
        _                              => "badge-minimal"
    };

    public static string ColorHex(this SeverityLevel s) => s switch
    {
        SeverityLevel.Minimal          => "#5ca074",
        SeverityLevel.Mild             => "#7ea97c",
        SeverityLevel.Moderate         => "#d9884a",
        SeverityLevel.ModeratelySevere => "#d26e50",
        SeverityLevel.Severe           => "#c0504d",
        _                              => "#5ca074"
    };
}

// ─── Question / Category ──────────────────────────────────────────────────────

public class Question
{
    public int Id { get; set; }
    public string Text { get; set; } = string.Empty;
    public bool ReverseScored { get; set; }
    public bool IsSafetyCritical { get; set; }

    public int ScoreAnswer(int raw)
    {
        raw = Math.Clamp(raw, 0, 3);
        return ReverseScored ? 3 - raw : raw;
    }
}

public class QuestionCategory
{
    public string Name { get; set; } = string.Empty;
    public string Icon { get; set; } = "🧠";
    public string Description { get; set; } = string.Empty;
    public string TimeFrame { get; set; } = "Over the past two weeks";
    public List<Question> Questions { get; set; } = new();
    public int MaxScore => Questions.Count * 3;
}

// ─── Results ──────────────────────────────────────────────────────────────────

public static class IconHelper
{
    public static string Resolve(string? icon, string? categoryName = null)
    {
        if (!string.IsNullOrWhiteSpace(icon))
        {
            string trimmed = icon.Trim();
            // Keep actual emojis (anything containing non-ASCII characters)
            if (trimmed.Any(ch => ch > 127))
                return trimmed;

            string key = trimmed.ToLowerInvariant();
            if (key.Contains("shield")) return "🛡️";
            if (key.Contains("alert") || key.Contains("warning") || key.Contains("triangle")) return "⚠️";
            if (key.Contains("activity") || key.Contains("zap") || key.Contains("pulse")) return "⚡";
            if (key.Contains("wind") || key.Contains("breeze")) return "🌬️";
            if (key.Contains("moon") || key.Contains("bed")) return "🌙";
            if (key.Contains("heart")) return "❤️";
            if (key.Contains("user") || key.Contains("group")) return "🤝";
            if (key.Contains("sun") || key.Contains("smile")) return "🌱";
            if (key.Contains("cloud") || key.Contains("rain")) return "🌧️";
            if (key.Contains("flame") || key.Contains("fire")) return "🔥";
            if (key.Contains("frown") || key.Contains("sad")) return "😔";
            if (key.Contains("brain")) return "🧠";
        }

        string cat = (categoryName ?? string.Empty).ToLowerInvariant();
        if (cat.Contains("depression") || cat.Contains("phq") || cat.Contains("anhedonia") || cat.Contains("mood")) return "😔";
        if (cat.Contains("anxiety") || cat.Contains("gad") || cat.Contains("panic") || cat.Contains("worry")) return "😰";
        if (cat.Contains("stress") || cat.Contains("pss") || cat.Contains("control") || cat.Contains("overwhelm")) return "⚡";
        if (cat.Contains("sleep") || cat.Contains("fatigue") || cat.Contains("energy")) return "🌙";
        if (cat.Contains("safety") || cat.Contains("crisis")) return "🛡️";
        if (cat.Contains("coping") || cat.Contains("support") || cat.Contains("social")) return "🤝";
        return "🧠";
    }
}

public class CategoryResult
{
    public string CategoryName { get; set; } = string.Empty;
    public string CategoryIcon { get; set; } = string.Empty;
    public int Score { get; set; }
    public int MaxScore { get; set; }
    public SeverityLevel Severity { get; set; }
    public double Percentage => MaxScore == 0 ? 0 : Math.Round(Score * 100.0 / MaxScore, 1);
    public string SafeIcon() => IconHelper.Resolve(CategoryIcon, CategoryName);
}

public class AssessmentResult
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime CompletedAt { get; set; } = DateTime.Now;
    public string? Focus { get; set; }
    public List<CategoryResult> Categories { get; set; } = new();
    public int TotalScore { get; set; }
    public int MaxPossibleScore { get; set; }
    public SeverityLevel OverallSeverity { get; set; }
    public bool SafetyFlagTriggered { get; set; }
    public string? AiInsight { get; set; }
    public double OverallPercentage =>
        MaxPossibleScore == 0 ? 0 : Math.Round(TotalScore * 100.0 / MaxPossibleScore, 1);
}

// ─── View Models ──────────────────────────────────────────────────────────────

public class AssessmentViewModel
{
    public List<QuestionCategory> Categories { get; set; } = new();
    public int TotalQuestions { get; set; }
}

public class SubmitAssessmentModel
{
    // Key = question id, Value = 0-3 answer
    [Required]
    public Dictionary<int, int> Answers { get; set; } = new();

    public List<QuestionCategory>? Categories { get; set; }
}

// ─── Chat ─────────────────────────────────────────────────────────────────────

public class ChatMessage
{
    public string Role { get; set; } = "user";   // "user" | "assistant"
    public string Content { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.Now;
}

public class ChatRequest
{
    [Required, MinLength(1), MaxLength(1500)]
    public string Message { get; set; } = string.Empty;
    public List<ChatMessage> History { get; set; } = new();
    public bool IncludeAssessmentContext { get; set; } = true;
}

public class ChatResponse
{
    public string Reply { get; set; } = string.Empty;
}

// ─── History ──────────────────────────────────────────────────────────────────

public class HistorySession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? UserId { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public string? Focus { get; set; }
    public int TotalScore { get; set; }
    public int MaxPossibleScore { get; set; }
    public double OverallPercentage { get; set; }
    public SeverityLevel OverallSeverity { get; set; }
    public bool SafetyFlagTriggered { get; set; }
    public List<CategoryResult> Categories { get; set; } = new();
    public string? AiInsight { get; set; }
}

// ─── Mind Map ─────────────────────────────────────────────────────────────────

public class MindMapNode
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Subtitle { get; set; }
    public string? Description { get; set; }
    public string? Icon { get; set; }
    public string? Badge { get; set; }
    public string? Color { get; set; }
    public string Type { get; set; } = "category"; // "root", "category", "status", "guidance", "resource", "action"
    public List<MindMapNode> Children { get; set; } = new();
}
