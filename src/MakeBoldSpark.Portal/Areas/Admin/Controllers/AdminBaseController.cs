namespace WebSpark.Portal.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = AdminAccess.Role)]
    public class AdminBaseController() : Controller
    {
    }
}
