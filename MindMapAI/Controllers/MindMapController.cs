using Microsoft.AspNetCore.Mvc;
using MindMapAI.Models;
using MindMapAI.Services;
using System.Text.Json;

namespace MindMapAI.Controllers;

public class MindMapController : Controller
{
    private readonly HistoryService _history;
    private readonly MindMapGeneratorService _mindMapGen;
    private readonly MindMapAIService _ai;

    private static readonly JsonSerializerOptions CamelCase = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public MindMapController(
        HistoryService history,
        MindMapGeneratorService mindMapGen,
        MindMapAIService ai)
    {
        _history = history;
        _mindMapGen = mindMapGen;
        _ai = ai;
    }

    // GET /MindMap
    public IActionResult Index()
    {
        var sessions = _history.LoadForUser(User.GetUserId()).OrderByDescending(s => s.Timestamp).ToList();
        var latest = sessions.FirstOrDefault();

        ViewBag.HasAssessment = latest != null;
        ViewBag.LatestSession = latest;

        return View();
    }

    // GET /MindMap/Data?mode=assessment|framework
    [HttpGet]
    public IActionResult Data(string mode = "assessment")
    {
        string lang = TranslationService.NormalizeLang(Request.Cookies["mindmap_lang"]);
        var sessions = _history.LoadForUser(User.GetUserId()).OrderByDescending(s => s.Timestamp).ToList();
        var latest = sessions.FirstOrDefault();

        if (mode == "assessment" && latest != null)
        {
            var assessmentResult = new AssessmentResult
            {
                Id = latest.Id,
                CompletedAt = latest.Timestamp,
                TotalScore = latest.TotalScore,
                MaxPossibleScore = latest.MaxPossibleScore,
                OverallSeverity = latest.OverallSeverity,
                SafetyFlagTriggered = latest.SafetyFlagTriggered,
                Categories = latest.Categories,
                AiInsight = latest.AiInsight
            };
            var coping = _ai.SuggestCopingStrategies(assessmentResult);
            var tree = _mindMapGen.GenerateFromAssessment(assessmentResult, coping, lang);
            // Use camelCase so JS can access .children, .title, .id etc.
            return new JsonResult(
                new { mode = "assessment", tree, completedAt = latest.Timestamp.ToString("dd MMM yyyy, h:mm tt") },
                CamelCase);
        }

        var defaultTree = _mindMapGen.GenerateDefaultKnowledgeGraph(lang);
        return new JsonResult(new { mode = "framework", tree = defaultTree }, CamelCase);
    }
}
