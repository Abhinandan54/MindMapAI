using Microsoft.AspNetCore.Mvc;
using MindMapAI.Models;
using MindMapAI.Services;

namespace MindMapAI.Controllers;

public class HomeController : Controller
{
    private readonly HistoryService _history;
    private readonly TranslationService _i18n;

    public HomeController(HistoryService history, TranslationService i18n)
    {
        _history = history;
        _i18n = i18n;
    }

    public IActionResult Index()
    {
        var sessions = _history.LoadForUser(User.GetUserId());
        ViewBag.TotalAssessments = sessions.Count;
        ViewBag.LatestSeverity   = sessions.OrderByDescending(s => s.Timestamp).FirstOrDefault()?.OverallSeverity;
        return View();
    }

    [HttpGet]
    public IActionResult I18nScript()
    {
        return Content($"window.MINDMAP_I18N = {_i18n.GetRawJson()};", "application/javascript; charset=utf-8");
    }

    public IActionResult Privacy() => View();
    public IActionResult Error()   => View();
}
