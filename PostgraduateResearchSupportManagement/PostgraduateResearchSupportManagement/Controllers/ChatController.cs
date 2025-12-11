using Microsoft.AspNetCore.Mvc;
using Google.Cloud.Firestore;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PostgraduateResearchSupportManagement.Controllers
{
    public class ChatController : Controller
    {
        private readonly FirestoreDb _db;

        public ChatController(FirestoreDb db)
        {
            _db = db;
        }

        public async Task<IActionResult> Chat()
        {
            var chatRef = _db.Collection("Chats").Document("MainChat");

            await chatRef.SetAsync(new { CreatedAt = DateTime.UtcNow }, SetOptions.MergeAll);

            var messagesSnap = await chatRef
                .Collection("Messages")
                .OrderBy("Timestamp")
                .GetSnapshotAsync();

            ViewBag.ChatId = chatRef.Id;
            ViewBag.Messages = messagesSnap.Documents
                .Select(d => d.ToDictionary())
                .ToList();

            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Send(string chatId, string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return RedirectToAction("Chat");

            var chatRef = _db.Collection("Chats").Document(chatId);

            await chatRef.Collection("Messages").AddAsync(new
            {
                SenderId = "User",
                Message = message,
                Timestamp = DateTime.UtcNow
            });

            return RedirectToAction("Chat");
        }
    }
}
