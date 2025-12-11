namespace PostgraduateResearchSupportManagement.Models.Submit
{
    public class QuotationRequest
    {
        public string University { get; set; }
        public string Department { get; set; }
        public string Qualification { get; set; }
        public string ResearchArea { get; set; }
        public string Reason { get; set; }
        public string Description { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
