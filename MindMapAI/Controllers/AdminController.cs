using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MindMapAI.Models;
using MindMapAI.Services;

namespace MindMapAI.Controllers;

[Authorize(Roles = AppRoles.Admin)]
public class AdminController : Controller
{
    private readonly UserService _users;
    private readonly HistoryService _history;
    private readonly ResourceService _resources;
    private readonly ReferralService _referrals;

    public AdminController(
        UserService users,
        HistoryService history,
        ResourceService resources,
        ReferralService referrals)
    {
        _users = users;
        _history = history;
        _resources = resources;
        _referrals = referrals;
    }

    [HttpGet]
    public IActionResult Index()
    {
        var sessions = _history.Load();
        var breakdown = Enum.GetValues<SeverityLevel>()
            .ToDictionary(s => s, s => sessions.Count(x => x.OverallSeverity == s));

        var vm = new AdminDashboardViewModel
        {
            TotalUsers = _users.GetAll().Count,
            TotalAssessments = sessions.Count,
            SafetyFlagCount = sessions.Count(s => s.SafetyFlagTriggered),
            PendingReferrals = _referrals.GetAll().Count(r => r.Status == "Pending"),
            SeverityBreakdown = breakdown,
            Users = _users.GetAll().OrderBy(u => u.Role).ThenBy(u => u.FullName).ToList(),
            Resources = _resources.GetAll()
        };

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult AddResource(SupportResource resource)
    {
        if (!ModelState.IsValid)
        {
            TempData["AdminMessage"] = "Please fill in all helpline fields.";
            return RedirectToAction(nameof(Index));
        }

        resource.Id = Guid.NewGuid();
        _resources.Add(resource);
        TempData["AdminMessage"] = $"Added resource: {resource.Name}";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult DeleteResource(Guid id)
    {
        _resources.Delete(id);
        TempData["AdminMessage"] = "Support resource removed.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult UpdateUserRole(Guid userId, string role)
    {
        if (userId == User.GetUserId())
        {
            TempData["AdminMessage"] = "You cannot change your own role while signed in.";
            return RedirectToAction(nameof(Index));
        }

        if (_users.UpdateRole(userId, role))
            TempData["AdminMessage"] = $"Updated user role to {role}.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult ToggleUserActive(Guid userId)
    {
        if (userId == User.GetUserId())
        {
            TempData["AdminMessage"] = "You cannot deactivate your own admin account.";
            return RedirectToAction(nameof(Index));
        }

        if (_users.ToggleActive(userId))
            TempData["AdminMessage"] = "User account status updated.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult CreateCounselor(string fullName, string email, string password)
    {
        var (success, error, user) = _users.CreateCounselorByAdmin(fullName, email, password);
        TempData["AdminMessage"] = success && user != null
            ? $"Counselor account created and activated for {user.FullName}."
            : (error ?? "Could not create counselor account.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult RejectUser(Guid userId)
    {
        if (userId == User.GetUserId())
        {
            TempData["AdminMessage"] = "You cannot delete your own account.";
            return RedirectToAction(nameof(Index));
        }

        if (_users.DeleteUser(userId))
            TempData["AdminMessage"] = "Account request removed.";

        return RedirectToAction(nameof(Index));
    }
}
