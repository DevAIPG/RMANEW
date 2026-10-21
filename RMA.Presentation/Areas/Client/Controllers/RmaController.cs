using Microsoft.AspNetCore.Mvc;

namespace RMA.Presentation.Areas.Client.Controllers
{
    [Area("Client")]
    public class RmaController : Controller
    {
        public IActionResult Index()
        {
            return RedirectToAction(
            actionName: "Index",
            controllerName: "Request",
            routeValues: new { area = "" });
        }
    }
}
