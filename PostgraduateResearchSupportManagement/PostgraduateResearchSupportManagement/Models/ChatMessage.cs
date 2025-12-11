namespace PostgraduateResearchSupportManagement.Models.Chat
{
    public class ChatMessage
    {
        public string Id { get; set; }
        public string StudentId { get; set; }
        public string ConsultantId { get; set; }
        public string SenderId { get; set; }
        public string Message { get; set; }
        public DateTime Timestamp { get; set; }
    }
}