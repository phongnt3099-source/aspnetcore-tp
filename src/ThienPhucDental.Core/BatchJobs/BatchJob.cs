using Abp.Domain.Entities;
using Abp.Domain.Entities.Auditing;
using Abp.MultiTenancy;
using System;

namespace ThienPhucDental.Invoices
{
    /// <summary>
    /// Lịch sử batch job — theo dõi tiến độ và kết quả.
    /// </summary>
    public class BatchJob : FullAuditedEntity<Guid>, IMayHaveTenant
    {
        public BatchJobType Type { get; set; }
        public BatchJobStatus Status { get; set; }

        public int TotalCount { get; set; }
        public int SuccessCount { get; set; }
        public int FailedCount { get; set; }

        public string ErrorMessage { get; set; }
        public string RequestData { get; set; }

        public DateTime? StartedAt { get; set; }
        public DateTime? CompletedAt { get; set; }

        public int? TenantId { get; set; }
        public long? UserId { get; set; }
    }

    public enum BatchJobType
    {
        CreateInvoice = 0,
        PublishInvoice = 1,
        CancelInvoice = 2,
        SyncCqt = 3
    }

    public enum BatchJobStatus
    {
        Queued = 0,
        Processing = 1,
        Completed = 2,
        PartialFailed = 3,
        Failed = 4
    }
}