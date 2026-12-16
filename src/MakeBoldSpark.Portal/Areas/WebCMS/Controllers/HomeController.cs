using MakeBoldSpark.Core.Interfaces;
using MakeBoldSpark.Core.Models;
using MakeBoldSpark.Core.Providers;

namespace WebSpark.Portal.Areas.WebCMS.Controllers
{
    /// <summary>
    /// Home controller for the WebSpark CMS area - provides dashboard and overview functionality
    /// </summary>
    public class HomeController : WebCMSBaseController
    {
        private readonly ILogger<HomeController> _logger;
        private readonly IWebsiteService _websiteService;
        private readonly IMenuService _menuService;
        private readonly IScopeInformation _scopeInfo;
        private readonly IBlogProvider _blogService;
        private readonly IPostProvider _postService;
        private readonly IAuthorProvider _authorService;

        /// <summary>
        /// Constructor for HomeController
        /// </summary>
        public HomeController(
            ILogger<HomeController> logger,
            IWebsiteService websiteService,
            IMenuService menuService,
            IScopeInformation scopeInfo,
            IBlogProvider blogService,
            IPostProvider postService,
            IAuthorProvider authorService)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _websiteService = websiteService ?? throw new ArgumentNullException(nameof(websiteService));
            _menuService = menuService ?? throw new ArgumentNullException(nameof(menuService));
            _scopeInfo = scopeInfo ?? throw new ArgumentNullException(nameof(scopeInfo));
            _blogService = blogService ?? throw new ArgumentNullException(nameof(blogService));
            _postService = postService ?? throw new ArgumentNullException(nameof(postService));
            _authorService = authorService ?? throw new ArgumentNullException(nameof(authorService));
        }

        /// <summary>
        /// Displays the dashboard with summary information and quick access to common tasks
        /// </summary>
        public async Task<IActionResult> Index()
        {
            ViewData["Title"] = "WebCMS Dashboard";
            ViewData["Description"] = "Content management system dashboard with quick access to blog posts, categories, authors, websites, and menus.";
            ViewData["Keywords"] = "cms dashboard,content management,blog management,webcms";
            ViewData["NoIndex"] = true; // Admin dashboard, not for public indexing
            
            try
            {
                // Get summary information for the dashboard
                var websiteCount = 0;
                var menuItemCount = 0;
                var postCount = 0;
                var authorCount = 0;
                var recentWebsites = Array.Empty<WebsiteModel>();
                var recentMenuItems = Array.Empty<MenuModel>();
                var recentPosts = Array.Empty<PostItem>();

                try
                {
                    // Get website information
                    var websites = _websiteService.Get();
                    websiteCount = websites.Count();
                    recentWebsites = [.. websites.OrderByDescending(w => w.ModifiedDT).Take(5)];

                    // Get menu information
                    var menuItems = _menuService.GetAllMenuItems();
                    menuItemCount = menuItems.Count();
                    recentMenuItems = [.. menuItems.OrderByDescending(m => m.LastModified).Take(5)];

                    // Get blog information
                    var posts = await _postService.GetPostItems();
                    postCount = posts.Count();
                    recentPosts = [.. posts.OrderByDescending(p => p.Published).Take(5)];

                    var authors = await _authorService.GetAuthors();
                    authorCount = authors.Count;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Unable to load all dashboard information");
                }

                // Pass data to the view
                ViewData["WebsiteCount"] = websiteCount;
                ViewData["MenuItemCount"] = menuItemCount;
                ViewData["PostCount"] = postCount;
                ViewData["AuthorCount"] = authorCount;
                ViewData["RecentWebsites"] = recentWebsites;
                ViewData["RecentMenuItems"] = recentMenuItems;
                ViewData["RecentPosts"] = recentPosts;

                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading WebSpark CMS dashboard");
                TempData["ErrorMessage"] = "An error occurred while loading the dashboard.";
                return View();
            }
        }

        /// <summary>
        /// Displays help/documentation for the WebSpark CMS system
        /// </summary>
        [HttpGet]
        public IActionResult Help()
        {
            return View();
        }
    }
}