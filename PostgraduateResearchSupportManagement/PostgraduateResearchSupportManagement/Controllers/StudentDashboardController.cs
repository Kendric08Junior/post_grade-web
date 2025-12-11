using Firebase.Auth;
using Google.Cloud.Firestore;
using Microsoft.AspNetCore.Mvc;
using PostgraduateResearchSupportManagement.Models;
using PostgraduateResearchSupportManagement.Models.Submit;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace PostgraduateResearchSupportManagement.Controllers
{
    public class StudentDashboardController : Controller
    {
        private readonly ILogger<StudentDashboardController> _logger;
        private readonly FirebaseAuthProvider _firebaseAuth;

        public StudentDashboardController(ILogger<StudentDashboardController> logger)
        {
            _logger = logger;
            _firebaseAuth = new FirebaseAuthProvider(
                new FirebaseConfig("AIzaSyD4XChuQWNMnhS6nQnIweT0qIwzLAIoBfU")
            );
        }

        // GET: Student Dashboard (LOAD ONLY EVALUATIONS)
        public async Task<IActionResult> StudentDashboard([FromServices] FirestoreDb db)
        {
            try
            {
                var userId = HttpContext.Session.GetString("AccessToken") ?? "anonymous";
                _logger.LogInformation($"Fetching submissions for UserId: {userId}");

                var submissionsQuery = db.Collection("submissions")
                                        .WhereEqualTo("UserId", userId);
                var snapshot = await submissionsQuery.GetSnapshotAsync();

                bool hasNotification = false;
                var submissionsWithEvaluations = new List<DocumentSubmission>();

                foreach (var doc in snapshot.Documents)
                {
                    if (doc.ContainsField("HasNotification") && doc.GetValue<bool>("HasNotification") == true)
                    {
                        hasNotification = true;
                        await doc.Reference.UpdateAsync("HasNotification", false); // ✅ Reset notification
                    }

                    if (!doc.ContainsField("Evaluations")) continue;

                    var evalList = doc.GetValue<List<Dictionary<string, object>>>("Evaluations");
                    if (evalList == null || !evalList.Any()) continue;

                    var evaluations = new List<Evaluation>();

                    foreach (var e in evalList)
                    {
                        DateTime submittedAt = DateTime.MinValue;
                        if (e.ContainsKey("SubmittedAt") && e["SubmittedAt"] is Timestamp ts)
                            submittedAt = ts.ToDateTime();

                        evaluations.Add(new Evaluation
                        {
                            ConsultantId = e.ContainsKey("ConsultantId") ? e["ConsultantId"]?.ToString() ?? "" : "",
                            Feedback = e.ContainsKey("Feedback") ? e["Feedback"]?.ToString() ?? "" : "",
                            Mark = e.ContainsKey("Mark") ? e["Mark"]?.ToString() ?? "" : "",
                            FileUrl = e.ContainsKey("FileUrl") ? e["FileUrl"]?.ToString() ?? "" : "",
                            Rating = e.ContainsKey("Rating") ? Convert.ToInt32(e["Rating"]) : 0,
                            SubmittedAt = submittedAt
                        });
                    }

                    submissionsWithEvaluations.Add(new DocumentSubmission
                    {
                        Id = doc.Id,
                        University = doc.ContainsField("University") ? doc.GetValue<string>("University") : "",
                        ResearchArea = doc.ContainsField("ResearchArea") ? doc.GetValue<string>("ResearchArea") : "",
                        Evaluations = evaluations
                    });
                }

                var orderedSubmissions = submissionsWithEvaluations
                                        .OrderByDescending(s => s.Evaluations.Max(ev => ev.SubmittedAt))
                                        .ToList();

                if (hasNotification)
                {
                    ViewBag.Notification = "✅ You have a new evaluation available!";
                }

                return View(orderedSubmissions);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading evaluations for student dashboard.");
                TempData["Error"] = "Failed to load evaluations. Please try again or contact support.";
                return View(new List<DocumentSubmission>());
            }
        }

        // POST: Quotation request
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Quotation(QuotationRequest vm, [FromServices] FirestoreDb db)
        {
            try
            {
                var userId = HttpContext.Session.GetString("AccessToken") ?? "anonymous";
                _logger.LogInformation($"Submitting quotation request for UserId: {userId}");

                var docRef = db.Collection("quotations").Document();

                await docRef.SetAsync(new
                {
                    vm.University,
                    vm.Department,
                    vm.Qualification,
                    vm.ResearchArea,
                    vm.Reason,
                    vm.Description,
                    CreatedAt = Timestamp.FromDateTime(DateTime.UtcNow),
                    UserId = userId
                });

                _logger.LogInformation($"Quotation request submitted: {docRef.Id}");
                TempData["Success"] = "Quotation request submitted successfully!";
                return RedirectToAction("StudentDashboard");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error submitting quotation request.");
                TempData["Error"] = "Failed to submit quotation request. Please try again.";
                return RedirectToAction("StudentDashboard");
            }
        }

        // POST: Submit research paper
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Submit(DocumentSubmission vm, IFormFile uploadedFile, [FromServices] FirestoreDb db)
        {
            try
            {
                string fileUrl = null;

                if (uploadedFile != null && uploadedFile.Length > 0)
                {
                    var allowedExtensions = new[] { ".pdf", ".doc", ".docx" };
                    var extension = Path.GetExtension(uploadedFile.FileName).ToLower();
                    if (!allowedExtensions.Contains(extension))
                    {
                        _logger.LogWarning($"Invalid file type for submission: {extension}");
                        TempData["Error"] = "Invalid file type. Only PDF, DOC, and DOCX are allowed.";
                        return RedirectToAction("StudentDashboard");
                    }

                    var uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/uploads");
                    Directory.CreateDirectory(uploadsFolder);

                    var fileName = Guid.NewGuid().ToString() + extension;
                    var filePath = Path.Combine(uploadsFolder, fileName);

                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await uploadedFile.CopyToAsync(stream);
                    }
                    _logger.LogInformation($"File uploaded to {filePath}");

                    fileUrl = $"/uploads/{fileName}";
                    _logger.LogInformation($"Generated file URL: {fileUrl}");
                }

                var userId = HttpContext.Session.GetString("AccessToken") ?? "anonymous";
                _logger.LogInformation($"Submitting document for UserId: {userId}");
                var docRef = db.Collection("submissions").Document();
                var docId = docRef.Id;

                await docRef.SetAsync(new Dictionary<string, object>
                {
                    { "Id", docId },
                    { "University", vm.University ?? "" },
                    { "Department", vm.Department ?? "" },
                    { "Qualification", vm.Qualification ?? "" },
                    { "ResearchArea", vm.ResearchArea ?? "" },
                    { "Reason", vm.Reason ?? "" },
                    { "Urgency", vm.Urgency ?? "" },
                    { "Description", vm.Description ?? "" },
                    { "FileUrl", fileUrl ?? "" },
                    { "CreatedAt", Timestamp.FromDateTime(DateTime.UtcNow) },
                    { "UserId", userId },
                    { "Evaluations", new List<object>() }
                });

                _logger.LogInformation($"Document submitted: {docId}, FileUrl: {fileUrl}, UserId: {userId}");
                TempData["Success"] = "Research paper submitted successfully!";
                return RedirectToAction("StudentDashboard");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error submitting document.");
                TempData["Error"] = "Failed to submit research paper. Please try again.";
                return RedirectToAction("StudentDashboard");
            }
        }
        [HttpGet]
        public IActionResult Logout()
        {
            // Clear all session data for the consultant
            HttpContext.Session.Clear();

            // Redirect to the MainHome action in HomeController
            return RedirectToAction("MainLogin", "Home");
        }



        [HttpGet]
        public async Task<IActionResult> MyQuotations([FromServices] FirestoreDb db)
        {
            try
            {
                var userId = HttpContext.Session.GetString("AccessToken") ?? "anonymous";

                var query = db.Collection("quotations").WhereEqualTo("UserId", userId);
                var snapshot = await query.GetSnapshotAsync();

                var quotations = new List<Dictionary<string, object>>();

                foreach (var doc in snapshot.Documents)
                {
                    var data = doc.ToDictionary();
                    data["Id"] = doc.Id;

                    // ✅ Convert QuotationResponse map if it exists
                    if (data.ContainsKey("QuotationResponse") && data["QuotationResponse"] is Dictionary<string, object> == false)
                    {
                        var response = doc.GetValue<Dictionary<string, object>>("QuotationResponse");
                        data["QuotationResponse"] = response;
                    }

                    quotations.Add(data);
                }

                ViewBag.Quotations = quotations; // ✅ You must set this for your view
                return View("MyQuotations");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading quotations for student.");
                TempData["Error"] = "Failed to load quotations.";
                ViewBag.Quotations = new List<Dictionary<string, object>>();
                return View("MyQuotations");
            }
        }

    }
}