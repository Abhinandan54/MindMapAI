using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MindMapAI.Models;
using MindMapAI.Services;

namespace MindMapAI.Controllers;

[Authorize(Roles = AppRoles.Counselor)]
public class CounselorController : Controller
{
    private readonly ReferralService _referrals;

    public CounselorController(ReferralService referrals)
    {
        _referrals = referrals;
    }

    [HttpGet]
    public IActionResult Index()
    {
        var referrals = _referrals.GetAll();
        return View(referrals);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Respond(Guid referralId, string counselorNote, string status = "Responded")
    {
        if (string.IsNullOrWhiteSpace(counselorNote))
        {
            TempData["CounselorMessage"] = "Please enter a brief guidance message before submitting.";
            return RedirectToAction(nameof(Index));
        }

        string counselorName = User.Identity?.Name ?? "Counselor";
        if (_referrals.Respond(referralId, counselorName, counselorNote, status))
            TempData["CounselorMessage"] = "Guidance response sent to the user.";

        return RedirectToAction(nameof(Index));
    }
}
