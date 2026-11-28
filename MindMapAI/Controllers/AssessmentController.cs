using Microsoft.AspNetCore.Mvc;
using MindMapAI.Models;
using MindMapAI.Services;
using System.Text.Json;

namespace MindMapAI.Controllers;

public class AssessmentController : Controller
{
    private readonly QuestionnaireService _questions;
    private readonly AssessmentScoringService _scorer;
    private readonly MindMapAIService _ai;
    private readonly HistoryService _history;
    private readonly MindMapGeneratorService _mindMapGen;

    public AssessmentController(
        QuestionnaireService questions,
        AssessmentScoringService scorer,
        MindMapAIService ai,
        HistoryService history,
        MindMapGeneratorService mindMapGen)
    {
        _questions = questions;
        _scorer = scorer;
        _ai = ai;
        _history = history;
        _mindMapGen = mindMapGen;
    }

    // GET /Assessment — renders Phase 1 baseline questions
    [HttpGet]
    public IActionResult Index()
    {
        var baselineCategories = _questions.GetBaselineQuestions();

        // Store Phase 1 categories in session for later scoring
        HttpContext.Session.SetString("Phase1Categories", JsonSerializer.Serialize(baselineCategories));

        var vm = new AssessmentViewModel
        {
            Categories = baselineCategories,
            TotalQuestions = baselineCategories.Sum(c => c.Questions.Count)
        };
        return View(vm);
    }

    // POST /Assessment/AnalyzeAndGenerate — receives Phase 1 answers, generates Phase 2 questions
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AnalyzeAndGenerate([FromBody] SubmitAssessmentModel model)
    {
        if (model?.Answers == null || model.Answers.Count == 0)
            return BadRequest("No answers submitted.");

        // Retrieve Phase 1 categories
        var phase1CatsJson = HttpContext.Session.GetString("Phase1Categories");
        List<QuestionCategory>? phase1Cats = null;
        if (!string.IsNullOrEmpty(phase1CatsJson))
        {
            try { phase1Cats = JsonSerializer.Deserialize<List<QuestionCategory>>(phase1CatsJson); } catch { }
        }
        phase1Cats ??= _questions.GetBaselineQuestions();

        // Score Phase 1 to understand preliminary severity
        var phase1Result = _scorer.Score(phase1Cats, model.Answers);

        // Generate personalized Phase 2 questions using AI in user's preferred language
        string lang = TranslationService.NormalizeLang(Request.Cookies["mindmap_lang"]);
        List<QuestionCategory>? phase2Cats = null;
        try
        {
            phase2Cats = await _ai.GenerateFollowUpQuestionsAsync(model.Answers, phase1Cats, phase1Result, lang);
        }
        catch { }

        // Fallback if AI fails or returns empty categories
        phase2Cats = phase2Cats?
            .Where(c => c.Questions != null && c.Questions.Count > 0)
            .ToList();
        if (phase2Cats == null || phase2Cats.Count == 0)
            phase2Cats = _questions.GeneratePhase2Fallback(phase1Result);

        // Re-number Phase 2 question IDs to continue from Phase 1
        int nextId = phase1Cats.SelectMany(c => c.Questions).Select(q => q.Id).DefaultIfEmpty(0).Max() + 1;
        foreach (var cat in phase2Cats)
        {
            foreach (var q in cat.Questions)
            {
                q.Id = nextId++;
            }
        }

        // Store Phase 2 categories in session
        HttpContext.Session.SetString("Phase2Categories", JsonSerializer.Serialize(phase2Cats));

        return Json(new
        {
            success = true,
            phase2Categories = phase2Cats,
            totalPhase2Questions = phase2Cats.Sum(c => c.Questions.Count)
        });
    }

    // POST /Assessment/Submit — receives all answers (Phase 1 + Phase 2), generates final results
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit([FromBody] SubmitAssessmentModel model)
    {
        if (model?.Answers == null || model.Answers.Count == 0)
            return BadRequest("No answers submitted.");

        // Retrieve Phase 1 and Phase 2 categories
        var phase1CatsJson = HttpContext.Session.GetString("Phase1Categories");
        var phase2CatsJson = HttpContext.Session.GetString("Phase2Categories");

        List<QuestionCategory>? phase1Cats = null;
        List<QuestionCategory>? phase2Cats = null;

        if (!string.IsNullOrEmpty(phase1CatsJson))
            try { phase1Cats = JsonSerializer.Deserialize<List<QuestionCategory>>(phase1CatsJson); } catch { }
        if (!string.IsNullOrEmpty(phase2CatsJson))
            try { phase2Cats = JsonSerializer.Deserialize<List<QuestionCategory>>(phase2CatsJson); } catch { }

        phase1Cats ??= _questions.GetBaselineQuestions();
        if (phase2Cats == null || phase2Cats.Count == 0)
        {
            // Fallback to client-supplied Phase 2 schema if session expired mid-assessment
            phase2Cats = model.Categories?
                .Where(c => c.Questions != null && c.Questions.Count > 0)
                .ToList() ?? new List<QuestionCategory>();
        }

        // Combine all categories
        var allCategories = new List<QuestionCategory>();
        allCategories.AddRange(phase1Cats);
        allCategories.AddRange(phase2Cats);

        // Score everything
        var result = _scorer.Score(allCategories, model.Answers);
        result.Focus = "Adaptive Two-Phase Assessment";

        // AI insight that references the adaptive nature in user's language
        string lang = TranslationService.NormalizeLang(Request.Cookies["mindmap_lang"]);
        result.AiInsight = await _ai.GenerateInsightAsync(result, lang);

        // Coping strategies matched to severity & elevated categories
        var coping = _ai.SuggestCopingStrategies(result);

        // Save to history (scoped to current user if signed in, or guest local)
        var session = new HistorySession
        {
            UserId = User.GetUserId(),
            Timestamp = result.CompletedAt,
            Focus = result.Focus,
            TotalScore = result.TotalScore,
            MaxPossibleScore = result.MaxPossibleScore,
            OverallPercentage = result.OverallPercentage,
            OverallSeverity = result.OverallSeverity,
            SafetyFlagTriggered = result.SafetyFlagTriggered,
            Categories = result.Categories,
            AiInsight = result.AiInsight
        };
        _history.Save(session);

        // Generate Mind Map tree
        var mindMapTree = _mindMapGen.GenerateFromAssessment(result, coping, lang);

        return Json(new
        {
            result = new
            {
                id = result.Id,
                completedAt = result.CompletedAt.ToString("dddd, dd MMM yyyy 'at' h:mm tt"),
                focus = result.Focus,
                totalScore = result.TotalScore,
                maxPossibleScore = result.MaxPossibleScore,
                overallPercentage = result.OverallPercentage,
                overallSeverity = result.OverallSeverity.Label(),
                overallSeverityClass = result.OverallSeverity.BadgeClass(),
                overallSeverityColor = result.OverallSeverity.ColorHex(),
                safetyFlagTriggered = result.SafetyFlagTriggered,
                aiInsight = result.AiInsight,
                categories = result.Categories.Select(c => new
                {
                    name = c.CategoryName,
                    icon = c.SafeIcon(),
                    score = c.Score,
                    maxScore = c.MaxScore,
                    percentage = c.Percentage,
                    severity = c.Severity.Label(),
                    color = c.Severity.ColorHex()
                })
            },
            coping = coping.Select(s => new
            {
                title = s.Title,
                description = s.Description,
                icon = s.Icon
            }),
            mindmap = mindMapTree
        });
    }
}
