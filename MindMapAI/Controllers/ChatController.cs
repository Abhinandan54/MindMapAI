using Microsoft.AspNetCore.Mvc;
using MindMapAI.Models;
using MindMapAI.Services;
using System.Text;
using System.Text.Json;

namespace MindMapAI.Controllers;

public class ChatController : Controller
{
    private readonly MindMapAIService _ai;
    private readonly HistoryService _history;

    public ChatController(MindMapAIService ai, HistoryService history)
    {
        _ai = ai;
        _history = history;
    }

    // GET /Chat
    public IActionResult Index()
    {
        ViewBag.LatestAssessment = _history.LoadForUser(User.GetUserId()).OrderByDescending(s => s.Timestamp).FirstOrDefault();
        return View();
    }

    // POST /Chat/Send — standard JSON (non-streaming fallback)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Send([FromBody] ChatRequest? request)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Message))
            return BadRequest();

        string? context = request.IncludeAssessmentContext ? BuildLatestAssessmentContext() : null;
        string lang = TranslationService.NormalizeLang(Request.Cookies["mindmap_lang"]);
        string reply = await _ai.ChatAsync(request.History ?? new(), request.Message, context, lang);
        return Json(new ChatResponse { Reply = reply });
    }

    // POST /Chat/Stream — Server-Sent Events streaming
    [HttpPost]
    [IgnoreAntiforgeryToken]   // SSE fetch sends the token in RequestVerificationToken header; validated below
    public async Task Stream([FromBody] ChatRequest? request)
    {
        // Validate the antiforgery token manually from the header
        var antiforgery = HttpContext.RequestServices.GetRequiredService<Microsoft.AspNetCore.Antiforgery.IAntiforgery>();
        try { await antiforgery.ValidateRequestAsync(HttpContext); }
        catch
        {
            Response.StatusCode = 400;
            return;
        }

        if (request is null || string.IsNullOrWhiteSpace(request.Message))
        {
            Response.StatusCode = 400;
            return;
        }

        Response.ContentType  = "text/event-stream";
        Response.Headers["Cache-Control"]     = "no-cache";
        Response.Headers["X-Accel-Buffering"] = "no";

        string? context = request.IncludeAssessmentContext ? BuildLatestAssessmentContext() : null;
        string lang = TranslationService.NormalizeLang(Request.Cookies["mindmap_lang"]);

        await foreach (var chunk in _ai.StreamChatAsync(
            request.History ?? new(), request.Message,
            HttpContext.RequestAborted, context, lang))
        {
            // SSE format: "data: <json>\n\n"
            var json = JsonSerializer.Serialize(new { chunk });
            var line = Encoding.UTF8.GetBytes($"data: {json}\n\n");
            await Response.Body.WriteAsync(line, HttpContext.RequestAborted);
            await Response.Body.FlushAsync(HttpContext.RequestAborted);
        }

        // Signal stream end
        var done = Encoding.UTF8.GetBytes("data: [DONE]\n\n");
        await Response.Body.WriteAsync(done, HttpContext.RequestAborted);
        await Response.Body.FlushAsync(HttpContext.RequestAborted);
    }

    private string? BuildLatestAssessmentContext()
    {
        var sessions = _history.LoadForUser(User.GetUserId())
            .OrderByDescending(s => s.Timestamp)
            .ToList();
        var latest = sessions.FirstOrDefault();
        if (latest == null) return null;

        var allCats = latest.Categories
            .OrderByDescending(c => c.Percentage)
            .Select(c => $"{c.CategoryName}: {c.Score}/{c.MaxScore} ({c.Percentage:0.#}%, {c.Severity.Label()})");

        string trendNote = "";
        if (sessions.Count >= 2)
        {
            var prev = sessions[1];
            double delta = Math.Round(latest.OverallPercentage - prev.OverallPercentage, 1);
            string dir = delta < 0 ? $"{Math.Abs(delta):0.#}% lower distress than" : delta > 0 ? $"{delta:0.#}% higher distress than" : "same level as";
            trendNote = $" Comparison with previous assessment ({prev.Timestamp:dd MMM yyyy}): {dir} previous ({prev.OverallSeverity.Label()}, {prev.OverallPercentage:0.#}%).";
        }

        string insightNote = string.IsNullOrWhiteSpace(latest.AiInsight) ? "" : $" Generated insight: \"{latest.AiInsight}\".";

        return $"Completed {latest.Timestamp:dd MMM yyyy 'at' h:mm tt}, Overall={latest.OverallSeverity.Label()} " +
               $"({latest.TotalScore}/{latest.MaxPossibleScore}, {latest.OverallPercentage:0.#}%), SafetyFlag={latest.SafetyFlagTriggered}. " +
               $"All Category Scores: [{string.Join("; ", allCats)}].{trendNote}{insightNote}";
    }

    // GET /Chat/TestKey — quick diagnostic (dev only)
    [HttpGet]
    public async Task<IActionResult> TestKey()
    {
        var env = HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>();
        if (!env.IsDevelopment())
            return NotFound();

        try
        {
            string reply = await _ai.ChatAsync(new(), "Say exactly: MindMapAI Gemini is connected.");
            return Json(new { status = "ok", reply, timestamp = DateTime.Now });
        }
        catch (Exception ex)
        {
            return Json(new { status = "error", error = ex.Message, timestamp = DateTime.Now });
        }
    }
}
