using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Firebase.Auth;
using Google.Cloud.Firestore;
using Microsoft.AspNetCore.Mvc;
using PostgraduateResearchSupportManagement.Models;
using PostgraduateResearchSupportManagement.Models.Submit;

namespace PostgraduateResearchSupportManagement.Controllers
{
    public class ConsultantDashboardController : Controller
    {
        private readonly ILogger<ConsultantDashboardController> _logger;

        public ConsultantDashboardController(ILogger<ConsultantDashboardController> logger)
        {
            _logger = logger;
        }

        // ================================
        // CONSULTANT DASHBOARD VIEW
        // ================================
        public async Task<IActionResult> ConsultantDashboard([FromServices] FirestoreDb db)
        {
            try
            {
                _logger.LogInformation("Fetching submissions for consultant dashboard.");
                QuerySnapshot snapshot = await db.Collection("submissions").GetSnapshotAsync();
                _logger.LogInformation($"Firestore returned {snapshot.Count} submissions.");

                var submissions = new List<DocumentSubmission>();

                foreach (var doc in snapshot.Documents)
                {
                    try
                    {
                        DateTime createdAt = DateTime.MinValue;
                        if (doc.TryGetValue("CreatedAt", out object tsObj) && tsObj is Timestamp ts)
                        {
                            createdAt = ts.ToDateTime();
                        }

                        ///////////////////////////////////////////////////////////////////
                        // === FETCH STUDENT NAME ===
                        string studentName = "Unknown Student";
                        var userId = doc.ContainsField("UserId") ? doc.GetValue<string>("UserId") : null;
                        if (!string.IsNullOrEmpty(userId))
                        {
                            var studentRef = db.Collection("students").Document(userId);
                            var studentSnap = await studentRef.GetSnapshotAsync();
                            if (studentSnap.Exists)
                            {
                                var data = studentSnap.ToDictionary();
                                var name = data.GetValueOrDefault("Name")?.ToString() ?? "";
                                var surname = data.GetValueOrDefault("Surname")?.ToString() ?? "";
                                studentName = $"{name} {surname}".Trim();
                                if (string.IsNullOrWhiteSpace(studentName)) studentName = name;
                            }
                        }
                        ///////////////////////////////////////////////////////////////////

                        var evaluations = new List<Evaluation>();
                        if (doc.ContainsField("Evaluations"))
                        {
                            var evalList = doc.GetValue<List<Dictionary<string, object>>>("Evaluations");
                            if (evalList != null)
                            {
                                foreach (var e in evalList)
                                {
                                    evaluations.Add(new Evaluation
                                    {
                                        ConsultantId = e.ContainsKey("ConsultantId") ? e["ConsultantId"]?.ToString() ?? "" : "",
                                        ConsultantName = e.ContainsKey("ConsultantName") ? e["ConsultantName"]?.ToString() ?? "" : "",
                                        Feedback = e.ContainsKey("Feedback") ? e["Feedback"]?.ToString() ?? "" : "",
                                        Mark = e.ContainsKey("Mark") ? e["Mark"]?.ToString() ?? "" : "",
                                        FileUrl = e.ContainsKey("FileUrl") ? e["FileUrl"]?.ToString() ?? "" : "",
                                        Rating = e.ContainsKey("Rating") ? Convert.ToInt32(e["Rating"]) : 0,
                                        SubmittedAt = e.ContainsKey("SubmittedAt") && e["SubmittedAt"] is Timestamp ts2
                                            ? ts2.ToDateTime()
                                            : DateTime.MinValue
                                    });
                                    _logger.LogInformation($"Parsed evaluation for submission {doc.Id}: ConsultantId={e["ConsultantId"]}, FileUrl={e["FileUrl"]}");
                                }
                            }
                        }

                        submissions.Add(new DocumentSubmission
                        {
                            Id = doc.Id,
                            StudentName = studentName,
                            University = doc.ContainsField("University") ? doc.GetValue<string>("University") : "",
                            Department = doc.ContainsField("Department") ? doc.GetValue<string>("Department") : "",
                            Qualification = doc.ContainsField("Qualification") ? doc.GetValue<string>("Qualification") : "",
                            ResearchArea = doc.ContainsField("ResearchArea") ? doc.GetValue<string>("ResearchArea") : "",
                            Reason = doc.ContainsField("Reason") ? doc.GetValue<string>("Reason") : "",
                            Urgency = doc.ContainsField("Urgency") ? doc.GetValue<string>("Urgency") : "",
                            Description = doc.ContainsField("Description") ? doc.GetValue<string>("Description") : "",
                            FileUrl = doc.ContainsField("FileUrl") ? doc.GetValue<string>("FileUrl") : "",
                            CreatedAt = createdAt,
                            Evaluations = evaluations
                        });

                        _logger.LogInformation($"Loaded submission: {doc.Id}, University: {doc.GetValue<string>("University")}, UserId: {doc.GetValue<string>("UserId")}");
                    }
                    catch (Exception innerEx)
                    {
                        _logger.LogError(innerEx, $"Failed to parse submission {doc.Id}");
                    }
                }

                //submissions = submissions.OrderByDescending(s => s.CreatedAt).ToList();
                // ===== FILTER: Consultant sees only submissions in their specialization =====
                var consultantSpecialization = HttpContext.Session.GetString("ConsultantSpecialization") ?? "";

                if (!string.IsNullOrWhiteSpace(consultantSpecialization))
                {
                    var spec = consultantSpecialization.Trim();
                    submissions = submissions
                        .Where(s => !string.IsNullOrWhiteSpace(s.Department) &&
                                    s.Department.Trim().Equals(spec, StringComparison.OrdinalIgnoreCase))
                        .OrderByDescending(s => s.CreatedAt)
                        .ToList();
                }
                else
                {
                    submissions = submissions.OrderByDescending(s => s.CreatedAt).ToList();
                }
                return View(submissions);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching submissions for consultant dashboard.");
                TempData["Error"] = "Failed to load submissions. Please try again.";
                return View(new List<DocumentSubmission>());
            }
        }

        // ================================
        // CONSULTANT EVALUATION ACTION
        // ================================



        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Evaluate(
    string submissionId,
    string feedback,
    string Mark,
    int rating,
    IFormFile uploadedFile,
    [FromServices] FirestoreDb db)
        {
            try
            {
                _logger.LogInformation($"Submitting evaluation for submission {submissionId}");

                string fileUrl = null;
                var consultantId = HttpContext.Session.GetString("AccessToken") ?? "anonymous";

                // === FETCH CONSULTANT NAME FROM FIRESTORE ===
                string consultantName = "Anonymous Consultant";
                var consultantRef = db.Collection("consultants").Document(consultantId);
                var consultantSnap = await consultantRef.GetSnapshotAsync();
                if (consultantSnap.Exists)
                {
                    var data = consultantSnap.ToDictionary();
                    var name = data.GetValueOrDefault("Name")?.ToString() ?? "";
                    var surname = data.GetValueOrDefault("Surname")?.ToString() ?? "";
                    consultantName = $"{name} {surname}".Trim();
                    if (string.IsNullOrWhiteSpace(consultantName))
                        consultantName = name; // fallback to just Name
                }

                var submissionRef = db.Collection("submissions").Document(submissionId);
                var docSnapshot = await submissionRef.GetSnapshotAsync();
                if (!docSnapshot.Exists)
                {
                    TempData["Error"] = "Submission not found!";
                    return RedirectToAction("ConsultantDashboard");
                }

                // === UPLOAD FILE IF PROVIDED ===
                if (uploadedFile != null && uploadedFile.Length > 0)
                {
                    var allowedExtensions = new[] { ".pdf", ".doc", ".docx" };
                    var extension = Path.GetExtension(uploadedFile.FileName).ToLower();
                    if (!allowedExtensions.Contains(extension))
                    {
                        TempData["Error"] = "Invalid file type. Only PDF, DOC, DOCX allowed.";
                        return RedirectToAction("ConsultantDashboard");
                    }

                    var folder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/uploads");
                    Directory.CreateDirectory(folder);
                    var fileName = Guid.NewGuid().ToString() + extension;
                    var filePath = Path.Combine(folder, fileName);

                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await uploadedFile.CopyToAsync(stream);
                    }
                    fileUrl = $"/uploads/{fileName}";
                }

                // === BUILD EVALUATION WITH ConsultantName ===
                var evaluation = new Dictionary<string, object>
        {
            { "ConsultantId", consultantId },
            { "ConsultantName", consultantName },   // ← THIS IS THE KEY LINE
            { "Feedback", feedback ?? "" },
            { "Mark", Mark ?? "" },
            { "FileUrl", fileUrl ?? "" },
            { "Rating", rating },
            { "SubmittedAt", Timestamp.FromDateTime(DateTime.UtcNow) }
        };

                // === SAVE TO FIRESTORE ===
                await submissionRef.UpdateAsync(new Dictionary<string, object>
        {
            { "Evaluations", FieldValue.ArrayUnion(evaluation) },
            { "Status", "Evaluated" },
            { "Progression", "Feedback available" },
            { "HasNotification", true }
        });

                TempData["Success"] = "Evaluation submitted successfully!";
                return RedirectToAction("ConsultantDashboard");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error submitting evaluation for {submissionId}.");
                TempData["Error"] = "Failed to submit evaluation. Please try again.";
                return RedirectToAction("ConsultantDashboard");
            }
        }


        //  [HttpPost]
        //  [ValidateAntiForgeryToken]
        //  public async Task<IActionResult> Evaluate(
        //string submissionId,
        //string feedback,
        //  string Mark,
        //int rating,
        //IFormFile uploadedFile,
        //[FromServices] FirestoreDb db)
        //  {
        //      try
        //      {
        //          _logger.LogInformation($"Submitting evaluation for submission {submissionId}");

        //          string fileUrl = null;
        //          var consultantId = HttpContext.Session.GetString("AccessToken") ?? "anonymous";
        //          var submissionRef = db.Collection("submissions").Document(submissionId);
        //          var docSnapshot = await submissionRef.GetSnapshotAsync();

        //          if (!docSnapshot.Exists)
        //          {
        //              TempData["Error"] = "Submission not found!";
        //              return RedirectToAction("ConsultantDashboard");
        //          }

        //          // Upload file if provided
        //          if (uploadedFile != null && uploadedFile.Length > 0)
        //          {
        //              var allowedExtensions = new[] { ".pdf", ".doc", ".docx" };
        //              var extension = Path.GetExtension(uploadedFile.FileName).ToLower();

        //              if (!allowedExtensions.Contains(extension))
        //              {
        //                  TempData["Error"] = "Invalid file type. Only PDF, DOC, DOCX allowed.";
        //                  return RedirectToAction("ConsultantDashboard");
        //              }

        //              var folder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/uploads");
        //              Directory.CreateDirectory(folder);

        //              var fileName = Guid.NewGuid().ToString() + extension;
        //              var filePath = Path.Combine(folder, fileName);

        //              using (var stream = new FileStream(filePath, FileMode.Create))
        //              {
        //                  await uploadedFile.CopyToAsync(stream);
        //              }

        //              fileUrl = $"/uploads/{fileName}";
        //          }

        //          //  Build evaluation data
        //          var evaluation = new Dictionary<string, object>
        //  {
        //      { "ConsultantId", consultantId },

        //      { "Feedback", feedback ?? "" },
        //      { "Mark", Mark ?? "" },
        //      { "FileUrl", fileUrl ?? "" },
        //      { "Rating", rating },
        //      { "SubmittedAt", Timestamp.FromDateTime(DateTime.UtcNow) }
        //  };

        //          //  Add evaluation + Notification flag
        //          await submissionRef.UpdateAsync(new Dictionary<string, object>
        //  {
        //      { "Evaluations", FieldValue.ArrayUnion(evaluation) },
        //      { "Status", "Evaluated" },
        //      { "Progression", "Feedback available" },
        //      { "HasNotification", true } //  STUDENT WILL SEE NOTIFICATION
        //  });

        //          TempData["Success"] = "Evaluation submitted successfully!";
        //          return RedirectToAction("ConsultantDashboard");
        //      }
        //      catch (Exception ex)
        //      {
        //          _logger.LogError(ex, $"Error submitting evaluation for {submissionId}.");
        //          TempData["Error"] = "Failed to submit evaluation. Please try again.";
        //          return RedirectToAction("ConsultantDashboard");
        //      }
        //  }
        // ================================
        // QUICK RATING ACTION
        // ================================

        //[HttpPost]
        //[ValidateAntiForgeryToken]
        //public async Task<IActionResult> RateSubmission(string submissionId, int rating, [FromServices] FirestoreDb db)
        //{
        //    try
        //    {
        //        if (string.IsNullOrEmpty(submissionId))
        //        {
        //            _logger.LogWarning("Invalid submission ID in RateSubmission.");
        //            TempData["Error"] = "Invalid submission ID.";
        //            return RedirectToAction("ConsultantDashboard");
        //        }

        //        var docRef = db.Collection("submissions").Document(submissionId);
        //        var snapshot = await docRef.GetSnapshotAsync();

        //        if (!snapshot.Exists)
        //        {
        //            _logger.LogWarning($"Submission {submissionId} not found in RateSubmission.");
        //            TempData["Error"] = "Submission not found.";
        //            return RedirectToAction("ConsultantDashboard");
        //        }

        //        var consultantId = HttpContext.Session.GetString("AccessToken") ?? "anonymous";
        //        _logger.LogInformation($"Rating submission {submissionId} by consultant {consultantId}");
        //        var evaluations = new List<Dictionary<string, object>>();

        //        if (snapshot.ContainsField("Evaluations"))
        //        {
        //            evaluations = snapshot.GetValue<List<Dictionary<string, object>>>("Evaluations");
        //        }

        //        var existingEval = evaluations
        //            .FirstOrDefault(e => e.ContainsKey("ConsultantId") && e["ConsultantId"].ToString() == consultantId);

        //        if (existingEval != null)
        //        {
        //            existingEval["Rating"] = rating;
        //            existingEval["SubmittedAt"] = Timestamp.FromDateTime(DateTime.UtcNow);
        //        }
        //        else
        //        {
        //            evaluations.Add(new Dictionary<string, object>
        //            {
        //                { "ConsultantId", consultantId },
        //                { "Rating", rating },
        //                { "Feedback", "Rated directly from performance section" },
        //                { "FileUrl", string.Empty },
        //                { "SubmittedAt", Timestamp.FromDateTime(DateTime.UtcNow) }
        //            });
        //        }

        //        await docRef.UpdateAsync("Evaluations", evaluations);
        //        _logger.LogInformation($"Rating {rating} saved for submission {submissionId} by consultant {consultantId}.");
        //        TempData["Success"] = "Rating saved successfully!";
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.LogError(ex, $"Error saving rating for submission {submissionId}.");
        //        TempData["Error"] = "Failed to save rating.";
        //    }

        //    return RedirectToAction("ConsultantDashboard");
        //}


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RateSubmission(string submissionId, int rating, [FromServices] FirestoreDb db)
        {
            try
            {
                if (string.IsNullOrEmpty(submissionId))
                {
                    _logger.LogWarning("Invalid submission ID in RateSubmission.");
                    TempData["Error"] = "Invalid submission ID.";
                    return RedirectToAction("ConsultantDashboard");
                }

                var docRef = db.Collection("submissions").Document(submissionId);
                var snapshot = await docRef.GetSnapshotAsync();
                if (!snapshot.Exists)
                {
                    _logger.LogWarning($"Submission {submissionId} not found in RateSubmission.");
                    TempData["Error"] = "Submission not found.";
                    return RedirectToAction("ConsultantDashboard");
                }

                var consultantId = HttpContext.Session.GetString("AccessToken") ?? "anonymous";

                // FETCH CONSULTANT NAME FROM FIRESTORE
                string consultantName = "Anonymous Consultant";
                var consultantRef = db.Collection("consultants").Document(consultantId);
                var consultantSnap = await consultantRef.GetSnapshotAsync();
                if (consultantSnap.Exists)
                {
                    var data = consultantSnap.ToDictionary();
                    var name = data.GetValueOrDefault("Name")?.ToString() ?? "";
                    var surname = data.GetValueOrDefault("Surname")?.ToString() ?? "";
                    consultantName = $"{name} {surname}".Trim();
                    if (string.IsNullOrWhiteSpace(consultantName))
                        consultantName = name;
                }

                _logger.LogInformation($"Rating submission {submissionId} by consultant {consultantId} ({consultantName})");

                var evaluations = new List<Dictionary<string, object>>();
                if (snapshot.ContainsField("Evaluations"))
                {
                    evaluations = snapshot.GetValue<List<Dictionary<string, object>>>("Evaluations") ?? new List<Dictionary<string, object>>();
                }

                var existingEval = evaluations
                    .FirstOrDefault(e => e.ContainsKey("ConsultantId") && e["ConsultantId"]?.ToString() == consultantId);

                if (existingEval != null)
                {
                    // Update existing evaluation
                    existingEval["Rating"] = rating;
                    existingEval["SubmittedAt"] = Timestamp.FromDateTime(DateTime.UtcNow);
                    // Ensure ConsultantName exists (in case it was rated before this update)
                    if (!existingEval.ContainsKey("ConsultantName"))
                        existingEval["ConsultantName"] = consultantName;
                }
                else
                {
                    // Create new evaluation with ConsultantName
                    evaluations.Add(new Dictionary<string, object>
            {
                { "ConsultantId", consultantId },
                { "ConsultantName", consultantName },                    // ADDED
                { "Rating", rating },
                { "Feedback", "Rated directly from performance section" },
                { "Mark", "" },                                          // Optional: keep consistent
                { "FileUrl", string.Empty },
                { "SubmittedAt", Timestamp.FromDateTime(DateTime.UtcNow) }
            });
                }

                // Save back to Firestore
                await docRef.UpdateAsync("Evaluations", evaluations);

                _logger.LogInformation($"Rating {rating} saved for submission {submissionId} by {consultantName}.");
                TempData["Success"] = "Rating saved successfully!";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error saving rating for submission {submissionId}.");
                TempData["Error"] = "Failed to save rating.";
            }

            return RedirectToAction("ConsultantDashboard");
        }

        [HttpGet]
        public IActionResult Logout()
        {
            // Clear all session data for the consultant
            HttpContext.Session.Clear();

            // Redirect to the MainHome action in HomeController
            return RedirectToAction("MainLogin", "Home");
        }
    }
  
}