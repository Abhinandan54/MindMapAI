using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MindMapAI.Models;
using MindMapAI.Services;

namespace MindMapAI.Controllers;

[Authorize]
public class HistoryController : Controller
{
    private readonly HistoryService   _history;
    private readonly MindMapAIService _ai;
    private readonly ReferralService  _referrals;

    public HistoryController(HistoryService history, MindMapAIService ai, ReferralService referrals)
    {
        _history   = history;
        _ai        = ai;
        _referrals = referrals;
    }

    // GET /History
    public async Task<IActionResult> Index()
    {
        var userId = User.GetUserId();
        string lang = TranslationService.NormalizeLang(Request.Cookies["mindmap_lang"]);
        var sessions = _history.LoadForUser(userId).OrderByDescending(s => s.Timestamp).ToList();
        ViewBag.TrendAnalysis = await _ai.AnalyzeTrendAsync(sessions, lang);
        ViewBag.Referrals = userId.HasValue ? _referrals.GetByUser(userId.Value) : new List<CounselorReferral>();
        return View(sessions);
    }

    // POST /History/RequestCounselor
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult RequestCounselor(Guid sessionId, string? userNote, bool consentGiven)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Challenge();

        if (!consentGiven)
        {
            TempData["HistoryMessage"] = "Consent checkbox is required before sharing your assessment with a counselor.";
            return RedirectToAction(nameof(Index));
        }

        var session = _history.LoadForUser(userId).FirstOrDefault(s => s.Id == sessionId);
        if (session == null)
        {
            TempData["HistoryMessage"] = "Assessment session not found.";
            return RedirectToAction(nameof(Index));
        }

        _referrals.Create(new CounselorReferral
        {
            UserId = userId.Value,
            UserDisplayName = User.Identity?.Name ?? "User",
            UserEmail = User.FindFirstValue(ClaimTypes.Email) ?? "",
            SessionId = session.Id,
            OverallSeverity = session.OverallSeverity,
            OverallPercentage = session.OverallPercentage,
            SafetyFlagTriggered = session.SafetyFlagTriggered,
            Categories = session.Categories,
            UserNote = userNote?.Trim()
        });

        TempData["HistoryMessage"] = "Your assessment summary has been shared with the Counselor Desk with your consent.";
        return RedirectToAction(nameof(Index));
    }

    // POST /History/Delete/{id}
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Delete(Guid id)
    {
        _history.DeleteForUser(id, User.GetUserId());
        return RedirectToAction(nameof(Index));
    }

    // POST /History/Clear
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Clear()
    {
        _history.ClearForUser(User.GetUserId());
        return RedirectToAction(nameof(Index));
    }
}
