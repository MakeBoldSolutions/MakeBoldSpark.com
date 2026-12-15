using TriviaSpark.JShow.Service;
using WebSpark.HttpClientUtility.MemoryCache;

namespace WebSpark.Portal.Areas.TriviaSpark.Controllers;

public class HomeController : TriviaSparkBaseController
{
    public HomeController(IMemoryCacheManager memoryCacheManager, IJShowService jShowService) : base(memoryCacheManager, jShowService)
    {
    }

    public IActionResult Index()
    {
        ViewData["Title"] = "TriviaSpark - Interactive Trivia Games";
        ViewData["Description"] = "Play trivia games, compete on leaderboards, and test your knowledge with TriviaSpark's J-Show Jeopardy-style format.";
        ViewData["Keywords"] = "triviaspark,trivia,quiz games,jeopardy,j-show,trivia questions,leaderboard,knowledge game";
        return View();
    }
}
