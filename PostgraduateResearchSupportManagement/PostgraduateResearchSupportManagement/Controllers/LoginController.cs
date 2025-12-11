using Firebase.Auth; // For login (email/password)
using FirebaseAdmin;
using FirebaseAdmin.Auth; // For server-side token verification
using Google.Cloud.Firestore;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using PostgraduateResearchSupportManagement.Models;
using PostgraduateResearchSupportManagement.Models.Admin;
using PostgraduateResearchSupportManagement.Models.Consultant;
using PostgraduateResearchSupportManagement.Models.Student;
using System.Threading.Tasks;

namespace PostgraduateResearchSupportManagement.Controllers
{
    public class LoginController : Controller
    {
        private readonly ILogger<LoginController> _logger;
        private readonly FirebaseAuthProvider _firebaseAuth;

        public LoginController(ILogger<LoginController> logger)
        {
            _logger = logger;
            _firebaseAuth = new FirebaseAuthProvider(
                new FirebaseConfig("AIzaSyD4XChuQWNMnhS6nQnIweT0qIwzLAIoBfU")
            );
        }

        // ----------------------------
        //        PAGE VIEWS
        // ----------------------------
        public IActionResult Index() => View();
        public IActionResult MainHome() => View();
        public IActionResult StudentLogin() => View();
        public IActionResult ConsultantLogin() => View();

        // ----------------------------
        //     FORGOT PASSWORD PAGE
        // ----------------------------
        [HttpGet]
        public IActionResult ForgotPassword() => View();

        [HttpPost]
        public async Task<IActionResult> ForgotPassword(string email)
        {
            if (string.IsNullOrEmpty(email))
            {
                _logger.LogWarning("ForgotPassword: Email field is empty.");
                ViewBag.ErrorMessage = "Please enter your email address.";
                return View();
            }

            try
            {
                _logger.LogInformation($"Sending password reset email to {email}");
                await _firebaseAuth.SendPasswordResetEmailAsync(email);
                _logger.LogInformation($"Password reset email sent successfully to {email}");
                ViewBag.SuccessMessage = "A password reset link has been sent to your email. Please check your inbox.";
                return View();
            }
            catch (Firebase.Auth.FirebaseAuthException ex)
            {
                var error = JsonConvert.DeserializeObject<ErrorModel>(ex.RequestData ?? "{}");
                var errorMessage = error?.message ?? "Failed to send reset email. Please try again.";
                _logger.LogError(ex, $"Failed to send password reset email to {email}: {errorMessage}");
                ViewBag.ErrorMessage = errorMessage;
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Unexpected error in ForgotPassword for email {email}");
                ViewBag.ErrorMessage = "An unexpected error occurred. Please try again.";
                return View();
            }
        }

        // ----------------------------
        //     STUDENT LOGIN
        // ----------------------------
        [HttpPost]
        public async Task<IActionResult> StudentLogin(StudentsLoginModel vm, [FromServices] FirestoreDb db)
        {
            try
            {
                _logger.LogInformation($"Attempting student login for email: {vm.StudentEmail}");
                var auth = await _firebaseAuth.SignInWithEmailAndPasswordAsync(vm.StudentEmail, vm.StudentPassword);
                HttpContext.Session.SetString("AccessToken", auth.User.LocalId);
                _logger.LogInformation($"Student login successful. UserId: {auth.User.LocalId}");

                DocumentReference docRef = db.Collection("students").Document(auth.User.LocalId);
                DocumentSnapshot snapshot = await docRef.GetSnapshotAsync();

                if (snapshot.Exists)
                {
                    var profile = snapshot.ToDictionary();
                    HttpContext.Session.SetString("UserName", profile["Name"]?.ToString() ?? "");
                    HttpContext.Session.SetString("UserUsername", profile["Username"]?.ToString() ?? "");
                    HttpContext.Session.SetString("UserEmail", profile["Email"]?.ToString() ?? "");
                    _logger.LogInformation($"Student profile loaded: Name={profile["Name"]}, Username={profile["Username"]}, Email={profile["Email"]}");
                    ViewBag.Name = profile["Name"];
                    ViewBag.Username = profile["Username"];
                }
                else
                {
                    _logger.LogWarning($"No student profile found in Firestore for UserId: {auth.User.LocalId}");
                }

                return RedirectToAction("StudentDashboard", "StudentDashboard");
            }
            catch (Firebase.Auth.FirebaseAuthException ex)
            {
                var error = JsonConvert.DeserializeObject<ErrorModel>(ex.RequestData ?? "{}");
                var errorMessage = error?.message ?? "An unexpected login error occurred.";
                _logger.LogError(ex, $"Student login failed for {vm.StudentEmail}: {errorMessage}");
                ModelState.AddModelError(string.Empty, errorMessage);
                return View(vm);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Unexpected error during student login for {vm.StudentEmail}");
                ModelState.AddModelError(string.Empty, "An unexpected error occurred. Please try again.");
                return View(vm);
            }
        }

        // ----------------------------
        //     CONSULTANT LOGIN
        // ----------------------------
        [HttpPost]
        public async Task<IActionResult> ConsultantLogin(ConLoginModel vm, [FromServices] FirestoreDb db)
        {
            try
            {
                _logger.LogInformation($"Attempting consultant login for email: {vm.Email}");
                var auth = await _firebaseAuth.SignInWithEmailAndPasswordAsync(vm.Email, vm.Password);
                HttpContext.Session.SetString("AccessToken", auth.User.LocalId);
                _logger.LogInformation($"Consultant login successful. UserId: {auth.User.LocalId}");

                DocumentReference docRef = db.Collection("consultants").Document(auth.User.LocalId);
                DocumentSnapshot snapshot = await docRef.GetSnapshotAsync();

                if (snapshot.Exists)
                {
                    var profile = snapshot.ToDictionary();
                    HttpContext.Session.SetString("UserName", profile["Name"]?.ToString() ?? "");
                    HttpContext.Session.SetString("UserUsername", profile["Username"]?.ToString() ?? "");
                    HttpContext.Session.SetString("UserEmail", profile["Email"]?.ToString() ?? "");

                    if (profile.ContainsKey("Specialization"))
                    {
                        //HttpContext.Session.SetString("UserSpecialization", profile["Specialization"]?.ToString() ?? "");
                        HttpContext.Session.SetString("ConsultantSpecialization", profile["Specialization"]?.ToString() ?? "");
                        ViewBag.Specialization = profile["Specialization"];
                    }
                    else
                    {
                        ViewBag.Specialization = "";
                    }

                    _logger.LogInformation($"Consultant profile loaded: Name={profile["Name"]}, Username={profile["Username"]}, Email={profile["Email"]}, Specialization={profile.GetValueOrDefault("Specialization", "")}");
                    ViewBag.Name = profile["Name"];
                    ViewBag.Username = profile["Username"];
                }
                else
                {
                    _logger.LogWarning($"No consultant profile found in Firestore for UserId: {auth.User.LocalId}");
                }

                return RedirectToAction("ConsultantDashboard", "ConsultantDashboard");
            }
            catch (Firebase.Auth.FirebaseAuthException ex)
            {
                var error = JsonConvert.DeserializeObject<ErrorModel>(ex.RequestData ?? "{}");
                var errorMessage = error?.message ?? "An unexpected login error occurred.";
                _logger.LogError(ex, $"Consultant login failed for {vm.Email}: {errorMessage}");
                ModelState.AddModelError(string.Empty, errorMessage);
                return View(vm);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Unexpected error during consultant login for {vm.Email}");
                ModelState.AddModelError(string.Empty, "An unexpected error occurred. Please try again.");
                return View(vm);
            }
        }

        // ----------------------------
        //     ADMIN LOGIN PAGE
        // ----------------------------
        [HttpGet]
        public IActionResult AdminLogin() => View();

        // ----------------------------
        //     ADMIN LOGIN POST (FIXED: Uses Firebase Admin SDK)
        // ----------------------------
        [HttpPost]
        public async Task<IActionResult> AdminLogin(AdminLoginModel vm, [FromServices] FirestoreDb db)
        {
            try
            {
                _logger.LogInformation($"Attempting admin login for email: {vm.Email}");
                var auth = await _firebaseAuth.SignInWithEmailAndPasswordAsync(vm.Email, vm.Password);
                var idToken = auth.FirebaseToken;

                // Use Firebase Admin SDK to verify token and check custom claims
                var decodedToken = await FirebaseAdmin.Auth.FirebaseAuth.DefaultInstance.VerifyIdTokenAsync(idToken);
                if (!decodedToken.Claims.TryGetValue("admin", out var isAdminObj) || !(bool)isAdminObj)
                {
                    _logger.LogWarning($"Login attempt with admin endpoint but no admin claim: {vm.Email}");
                    ViewBag.ErrorMessage = "You are not authorized as an admin.";
                    return View(vm);
                }

                // Store admin UID in session
                HttpContext.Session.SetString("AdminAccessToken", decodedToken.Uid);
                _logger.LogInformation($"Admin login successful. UID: {decodedToken.Uid}");

                // Optional: Load admin profile from Firestore
                var adminRef = db.Collection("admins").Document(decodedToken.Uid);
                var snap = await adminRef.GetSnapshotAsync();
                if (snap.Exists)
                {
                    var profile = snap.ToDictionary();
                    HttpContext.Session.SetString("AdminName", profile["Name"]?.ToString() ?? "");
                    HttpContext.Session.SetString("AdminEmail", profile["Email"]?.ToString() ?? "");
                }

                return RedirectToAction("AdminDashboard", "Admin");
            }
            catch (Firebase.Auth.FirebaseAuthException ex)
            {
                var error = JsonConvert.DeserializeObject<ErrorModel>(ex.RequestData ?? "{}");
                var msg = error?.message ?? "Invalid email or password.";
                _logger.LogError(ex, $"Admin login failed: {msg}");
                ViewBag.ErrorMessage = msg;
                return View(vm);
            }
            catch (FirebaseException ex) when (ex.Message.Contains("INVALID_ID_TOKEN"))
            {
                _logger.LogError(ex, "Invalid Firebase ID token");
                ViewBag.ErrorMessage = "Authentication failed. Please try again.";
                return View(vm);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error in AdminLogin");
                ViewBag.ErrorMessage = "An unexpected error occurred.";
                return View(vm);
            }
        }

        // ----------------------------
        //     ADMIN LOGOUT
        // ----------------------------
        [HttpGet]
        public IActionResult AdminLogout()
        {
            HttpContext.Session.Remove("AdminAccessToken");
            HttpContext.Session.Remove("AdminName");
            HttpContext.Session.Remove("AdminEmail");
            return RedirectToAction("MainHome", "Home");
        }
    }
}