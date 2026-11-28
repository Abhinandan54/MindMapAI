using MindMapAI.Models;

namespace MindMapAI.Services;

/// <summary>
/// Pure scoring logic: turns a flat answers dictionary into an AssessmentResult.
/// </summary>
public class AssessmentScoringService
{
    public AssessmentResult Score(List<QuestionCategory> categories, Dictionary<int, int> answers)
    {
        var result = new AssessmentResult();

        foreach (var cat in categories)
        {
            var cr = new CategoryResult
            {
                CategoryName = cat.Name,
                CategoryIcon = cat.Icon,
                MaxScore     = cat.MaxScore
            };

            foreach (var q in cat.Questions)
            {
                int raw = answers.TryGetValue(q.Id, out int v) ? v : 0;
                cr.Score += q.ScoreAnswer(raw);
                if (q.IsSafetyCritical && raw > 0)
                    result.SafetyFlagTriggered = true;
            }

            cr.Severity = ClassifyCategory(cat.Name, cr.Score, cr.Percentage);
            result.Categories.Add(cr);
        }

        result.TotalScore       = result.Categories.Sum(c => c.Score);
        result.MaxPossibleScore = result.Categories.Sum(c => c.MaxScore);
        result.OverallSeverity  = Classify(result.OverallPercentage);
        result.CompletedAt      = DateTime.Now;
        return result;
    }

    /// <summary>
    /// Uses standardized clinical cutoffs for PHQ-9 and GAD-7, and percentage bands otherwise.
    /// </summary>
    public static SeverityLevel ClassifyCategory(string categoryName, int score, double pct)
    {
        if (categoryName.Contains("PHQ-9", StringComparison.OrdinalIgnoreCase))
        {
            return score switch
            {
                <= 4  => SeverityLevel.Minimal,
                <= 9  => SeverityLevel.Mild,
                <= 14 => SeverityLevel.Moderate,
                <= 19 => SeverityLevel.ModeratelySevere,
                _     => SeverityLevel.Severe
            };
        }

        if (categoryName.Contains("GAD-7", StringComparison.OrdinalIgnoreCase))
        {
            return score switch
            {
                <= 4  => SeverityLevel.Minimal,
                <= 9  => SeverityLevel.Mild,
                <= 14 => SeverityLevel.Moderate,
                _     => SeverityLevel.Severe
            };
        }

        return Classify(pct);
    }

    public static SeverityLevel Classify(double pct) => pct switch
    {
        <= 20 => SeverityLevel.Minimal,
        <= 40 => SeverityLevel.Mild,
        <= 60 => SeverityLevel.Moderate,
        <= 80 => SeverityLevel.ModeratelySevere,
        _     => SeverityLevel.Severe
    };
}
