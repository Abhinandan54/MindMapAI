using Microsoft.AspNetCore.Mvc;
using MindMapAI.Services;

namespace MindMapAI.Controllers;

public class ResourcesController : Controller
{
    private readonly ResourceService _resources;

    public ResourcesController(ResourceService resources)
    {
        _resources = resources;
    }

    public IActionResult Index() => View(_resources.GetAll());
}
