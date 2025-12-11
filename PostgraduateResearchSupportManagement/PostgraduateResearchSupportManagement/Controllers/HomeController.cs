using Firebase.Auth;
using Microsoft.AspNetCore.Mvc;
using PostgraduateResearchSupportManagement.Models;
using System.Diagnostics;

namespace PostgraduateResearchSupportManagement.Controllers
{
    public class HomeController : Controller

    {
        private readonly ILogger<HomeController> _logger;

        FirebaseAuthProvider _firebseAuth;
        public HomeController(ILogger<HomeController> logger)
        {
            _logger = logger;
            _firebseAuth= new FirebaseAuthProvider(new FirebaseConfig("AIzaSyD4XChuQWNMnhS6nQnIweT0qIwzLAIoBfU"));
        }
        public IActionResult Logout()
        {
            HttpContext.Session.Clear();  
            return RedirectToAction("MainLogin"); 
        }
        public IActionResult Index()
        {
            return View();
        }


        public IActionResult ContactUs()
        {
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        public IActionResult MainHome()
        {
            return View();
        }

        public IActionResult MainLogin()
        {
            return View();
        }
        public IActionResult AboutUs()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
