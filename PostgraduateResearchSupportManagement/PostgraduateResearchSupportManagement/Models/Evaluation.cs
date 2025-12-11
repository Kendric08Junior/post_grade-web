namespace PostgraduateResearchSupportManagement.Models
{
    public class Evaluation
    {
            public string ConsultantId { get; set; }
            public string ConsultantName { get; set; } = "";
            public string Feedback { get; set; }
            public string FileUrl { get; set; }
            public int Rating { get; set; }

        public string Mark { get; set; }
        public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
        }

    }

