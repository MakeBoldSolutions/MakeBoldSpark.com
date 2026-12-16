namespace WebSpark.Portal.Areas.Admin.Controllers;

public class HomeController() : AdminBaseController
{
    public IActionResult Index()
    {
        ViewData["Title"] = "Admin Dashboard";
        ViewData["Description"] = "Administrator dashboard for managing users, roles, and system settings.";
        ViewData["Keywords"] = "admin,dashboard,user management,roles,system settings";
        ViewData["NoIndex"] = true; // Admin interface, not for public indexing
        return View();
    }
}
