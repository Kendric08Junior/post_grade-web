namespace PostgraduateResearchSupportManagement.Models.Submit
{

    public class DocumentSubmission
    {
        public string Id { get; set; }
        public string StudentName { get; set; } = "";
        public string University { get; set; }
        public string Department { get; set; }
        public string Qualification { get; set; }
        public string ResearchArea { get; set; }
        public string Reason { get; set; }
        public string Urgency { get; set; }
        public string Description { get; set; }
        public string Status { get; set; }
        public string FileUrl { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public List<Evaluation> Evaluations { get; set; } = new List<Evaluation>();
    }
}