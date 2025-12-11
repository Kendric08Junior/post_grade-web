using FirebaseAdmin.Auth;
using Google.Cloud.Firestore;
using Microsoft.AspNetCore.Mvc;
using PostgraduateResearchSupportManagement.Models;
using PostgraduateResearchSupportManagement.Models.Consultant;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PostgraduateResearchSupportManagement.Controllers
{
    [Route("admin")]
    public class AdminController : Controller
    {
        private readonly ILogger<AdminController> _logger;

        public AdminController(ILogger<AdminController> logger)
        {
            _logger = logger;
        }

        // -------------------------------------------------
        // 1. Admin Guard
        // -------------------------------------------------
        private IActionResult RequireAdmin()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("AdminAccessToken")))
                return RedirectToAction("AdminLogin", "Login");
            return null;
        }

        // -------------------------------------------------
        // 2. Admin Dashboard – GET
        // -------------------------------------------------
        [HttpGet("dashboard")]
        public async Task<IActionResult> AdminDashboard([FromServices] FirestoreDb db)
        {
            var redirect = RequireAdmin();
            if (redirect != null) return redirect;

            var consultants = new List<ConsultantViewModel>();
            var snapshot = await db.Collection("consultants").GetSnapshotAsync();

            foreach (var doc in snapshot.Documents)
            {
                var data = doc.ToDictionary();

                consultants.Add(new ConsultantViewModel
                {
                    Id = doc.Id,
                    Name = data.GetValueOrDefault("Name")?.ToString() ?? "Unknown",
                    Surname = data.GetValueOrDefault("Surname")?.ToString() ?? "Unknown",
                    Username = data.GetValueOrDefault("Username")?.ToString() ?? "N/A",
                    Email = data.GetValueOrDefault("Email")?.ToString() ?? "N/A",
                    Specialization = data.GetValueOrDefault("Specialization")?.ToString() ?? "None"
                });
            }

            ViewBag.Consultants = consultants;
            ViewBag.AdminName = HttpContext.Session.GetString("AdminName") ?? "Admin";
            return View();
        }

        // -------------------------------------------------
        // 3. Delete Consultant – POST
        // -------------------------------------------------
        [HttpPost("delete-consultant/{uid}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConsultant(string uid, [FromServices] FirestoreDb db)
        {
            var redirect = RequireAdmin();
            if (redirect != null) return redirect;

            try
            {
                // Delete from Firebase Auth
                await FirebaseAuth.DefaultInstance.DeleteUserAsync(uid);

                // Delete from Firestore
                await db.Collection("consultants").Document(uid).DeleteAsync();

                _logger.LogInformation($"Admin deleted consultant UID: {uid}");
                TempData["Success"] = "Consultant deleted successfully.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to delete consultant UID: {uid}");
                TempData["Error"] = "Failed to delete consultant.";
            }

            return RedirectToAction(nameof(AdminDashboard));
        }



        // GET: /admin/create-consultant
        [HttpGet("create-consultant")]
        public IActionResult CreateConsultant()
        {
            var redirect = RequireAdmin();
            if (redirect != null) return redirect;

            return View(new ConRegisterModel());
        }

        // POST: /admin/create-consultant
        [HttpPost("create-consultant")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateConsultant(ConRegisterModel model, [FromServices] FirestoreDb db)
        {
            var redirect = RequireAdmin();
            if (redirect != null) return redirect;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                // 1. Create user in Firebase Auth
                var auth = FirebaseAuth.DefaultInstance;
                var userArgs = new UserRecordArgs
                {
                    Email = model.Email,
                    Password = model.Password,
                    DisplayName = $"{model.Name} {model.Surname}"
                };

                var userRecord = await auth.CreateUserAsync(userArgs);
                string uid = userRecord.Uid;

                // 2. Save profile in Firestore
                var consultantData = new Dictionary<string, object>
        {
            { "Name", model.Name },
            { "Surname", model.Surname },
            { "Username", model.Username },
            { "Email", model.Email },
            { "Specialization", model.Specialization }
        };

                await db.Collection("consultants").Document(uid).SetAsync(consultantData);

                _logger.LogInformation($"Admin created consultant: {model.Email} (UID: {uid})");
                TempData["Success"] = $"Consultant {model.Name} {model.Surname} created successfully.";
            }
            catch (FirebaseAuthException ex)
            {
                _logger.LogError(ex, $"Failed to create consultant: {model.Email}");
                ModelState.AddModelError("", ex.Message.Contains("email-already-exists")
                    ? "This email is already in use."
                    : "Failed to create account. Please try again.");
                return View(model);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error creating consultant");
                ModelState.AddModelError("", "An unexpected error occurred.");
                return View(model);
            }

            return RedirectToAction(nameof(AdminDashboard));
        }


        //==================================================================================
        [HttpPost("draft-quotation/{id}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DraftQuotation(string id, string price, string timeline, string notes, [FromServices] FirestoreDb db)
        {
            var redirect = RequireAdmin();
            if (redirect != null) return redirect;

            try
            {
                var docRef = db.Collection("quotations").Document(id);

                var responseData = new Dictionary<string, object>
{
    { "Price", price },
    { "Timeline", timeline },
    { "Notes", notes },
    { "Status", "Drafted" },
    { "ConsultantId", HttpContext.Session.GetString("AdminName") ?? "Admin" },
    { "CreatedAt", Timestamp.FromDateTime(DateTime.UtcNow) }
};

                await docRef.UpdateAsync("QuotationResponse", responseData);

                TempData["Success"] = "Quotation drafted and sent successfully!";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error drafting quotation.");
                TempData["Error"] = "Failed to draft quotation.";
            }

            return RedirectToAction("ViewQuotations");
        }
        // -------------------------------------------------
        // 4. View Quotations – GET
        // -------------------------------------------------
        [HttpGet("view-quotations")]
        public async Task<IActionResult> ViewQuotations([FromServices] FirestoreDb db)
        {
            var redirect = RequireAdmin();
            if (redirect != null) return redirect;

            try
            {
                var snapshot = await db.Collection("quotations").GetSnapshotAsync();
                var quotations = new List<Dictionary<string, object>>();

                foreach (var doc in snapshot.Documents)
                {
                    if (!doc.Exists) continue;

                    var data = doc.ToDictionary();
                    data["Id"] = doc.Id;

                    // Normalize field names (ensure all exist)
                    data.TryAdd("University", data.GetValueOrDefault("University") ?? "N/A");
                    data.TryAdd("Department", data.GetValueOrDefault("Department") ?? "N/A");
                    data.TryAdd("Qualification", data.GetValueOrDefault("Qualification") ?? "N/A");
                    data.TryAdd("ResearchArea", data.GetValueOrDefault("ResearchArea") ?? "N/A");
                    data.TryAdd("Reason", data.GetValueOrDefault("Reason") ?? "N/A");
                    data.TryAdd("Description", data.GetValueOrDefault("Description") ?? "N/A");
                    data.TryAdd("UserId", data.GetValueOrDefault("UserId") ?? "N/A");
                    data.TryAdd("CreatedAt", data.GetValueOrDefault("CreatedAt") ?? "N/A");

                    quotations.Add(data);
                }

                // Order by CreatedAt descending if possible
                quotations = quotations.OrderByDescending(q => q["CreatedAt"].ToString()).ToList();

                ViewBag.Quotations = quotations;
                ViewBag.AdminName = HttpContext.Session.GetString("AdminName") ?? "Admin";
                return View("ViewQuotations");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving quotations from Firestore.");
                TempData["Error"] = "Failed to load quotation requests.";
                ViewBag.Quotations = new List<Dictionary<string, object>>();
                return View("ViewQuotations");
            }
        }




    }
}