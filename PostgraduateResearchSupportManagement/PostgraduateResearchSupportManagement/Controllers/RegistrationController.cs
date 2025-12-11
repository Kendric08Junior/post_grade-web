using Firebase.Auth;
using Google.Cloud.Firestore;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using PostgraduateResearchSupportManagement.Models;
using PostgraduateResearchSupportManagement.Models.Consultant;
using PostgraduateResearchSupportManagement.Models.Student;
using System;
using System.Threading.Tasks;

namespace PostgraduateResearchSupportManagement.Controllers
{
    public class RegistrationController : Controller
    {
        private readonly ILogger<RegistrationController> _logger;
        private readonly FirebaseAuthProvider _firebaseAuth;

        public RegistrationController(ILogger<RegistrationController> logger)
        {
            _logger = logger;
            _firebaseAuth = new FirebaseAuthProvider(
                new FirebaseConfig("AIzaSyD4XChuQWNMnhS6nQnIweT0qIwzLAIoBfU")
            );
        }

        public IActionResult StudentRegistration() => View();
        public IActionResult ConsultantRegistration() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RegistrationStudent(
            StudentsRegisterModel vm,
            [FromServices] FirestoreDb db)
        {
            if (!ModelState.IsValid)
            {
                _logger.LogWarning("Student registration failed: Invalid model state.");
                return View(vm);
            }

            try
            {
                _logger.LogInformation($"Attempting student registration for email: {vm.Email}");
                var auth = await _firebaseAuth.CreateUserWithEmailAndPasswordAsync(vm.Email, vm.Password);
                var login = await _firebaseAuth.SignInWithEmailAndPasswordAsync(vm.Email, vm.Password);

                HttpContext.Session.SetString("AccessToken", auth.User.LocalId); // Use LocalId
                HttpContext.Session.SetString("UserName", vm.Name ?? "");
                HttpContext.Session.SetString("UserUsername", vm.Username ?? "");
                _logger.LogInformation($"Student registered successfully. UserId: {auth.User.LocalId}");

                DocumentReference docRef = db.Collection("students").Document(auth.User.LocalId);
                await docRef.SetAsync(new
                {
                    Name = vm.Name ?? "",
                    Surname = vm.Surname ?? "",
                    Email = vm.Email ?? "",
                    Username = vm.Username ?? "",
                    CreatedAt = DateTime.UtcNow
                });
                _logger.LogInformation($"Student profile saved to Firestore: UserId={auth.User.LocalId}, Email={vm.Email}");

                return RedirectToAction("StudentDashboard", "StudentDashboard");
            }
            catch (FirebaseAuthException ex)
            {
                var error = JsonConvert.DeserializeObject<ErrorModel>(ex.RequestData ?? "{}");
                var errorMessage = error?.message ?? "An unexpected error occurred during registration.";
                _logger.LogError(ex, $"Student registration failed for {vm.Email}: {errorMessage}");
                ModelState.AddModelError(string.Empty, errorMessage);
                return View(vm);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Unexpected error during student registration for {vm.Email}");
                ModelState.AddModelError(string.Empty, "An unexpected error occurred. Please try again.");
                return View(vm);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConsultantRegistration(
            ConRegisterModel vm,
            [FromServices] FirestoreDb db)
        {
            if (!ModelState.IsValid)
            {
                _logger.LogWarning("Consultant registration failed: Invalid model state.");
                return View(vm);
            }

            try
            {
                _logger.LogInformation($"Attempting consultant registration for email: {vm.Email}");
                var auth = await _firebaseAuth.CreateUserWithEmailAndPasswordAsync(vm.Email, vm.Password);
                var login = await _firebaseAuth.SignInWithEmailAndPasswordAsync(vm.Email, vm.Password);

                HttpContext.Session.SetString("AccessToken", auth.User.LocalId); // Use LocalId
                HttpContext.Session.SetString("UserName", vm.Name ?? "");
                HttpContext.Session.SetString("UserUsername", vm.Username ?? "");
                if (!string.IsNullOrEmpty(vm.Specialization))
                {
                    HttpContext.Session.SetString("UserSpecialization", vm.Specialization);
                }
                _logger.LogInformation($"Consultant registered successfully. UserId: {auth.User.LocalId}");

                DocumentReference docRef = db.Collection("consultants").Document(auth.User.LocalId);
                await docRef.SetAsync(new
                {
                    Name = vm.Name ?? "",
                    Surname = vm.Surname ?? "",
                    Email = vm.Email ?? "",
                    Username = vm.Username ?? "",
                    Specialization = vm.Specialization ?? "",
                    CreatedAt = DateTime.UtcNow
                });
                _logger.LogInformation($"Consultant profile saved to Firestore: UserId={auth.User.LocalId}, Email={vm.Email}, Specialization={vm.Specialization}");

                return RedirectToAction("ConsultantDashboard", "ConsultantDashboard");
            }
            catch (FirebaseAuthException ex)
            {
                var error = JsonConvert.DeserializeObject<ErrorModel>(ex.RequestData ?? "{}");
                var errorMessage = error?.message ?? "An unexpected error occurred during registration.";
                _logger.LogError(ex, $"Consultant registration failed for {vm.Email}: {errorMessage}");
                ModelState.AddModelError(string.Empty, errorMessage);
                return View(vm);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Unexpected error during consultant registration for {vm.Email}");
                ModelState.AddModelError(string.Empty, "An unexpected error occurred. Please try again.");
                return View(vm);
            }
        }
    }
}