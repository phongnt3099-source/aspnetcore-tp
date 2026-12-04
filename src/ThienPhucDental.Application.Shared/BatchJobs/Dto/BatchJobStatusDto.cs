using System;

namespace ThienPhucDental.BatchJobs.Dto
{
    public class BatchJobStatusDto
    {
        public Guid BatchId { get; set; }
        public string Status { get; set; } // "Queued", "Processing", "Completed", "Failed"
        public int TotalCount { get; set; }
        public int SuccessCount { get; set; }
        public int FailedCount { get; set; }
        public string ErrorMessage { get; set; }
        public DateTime? StartedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
    }
}