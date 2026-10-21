using Microsoft.AspNetCore.Mvc;

namespace RMA.Presentation.Controllers
{
    public class RequestController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
