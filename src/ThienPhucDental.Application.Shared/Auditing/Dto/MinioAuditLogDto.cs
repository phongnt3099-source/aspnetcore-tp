using Abp.Application.Services.Dto;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json.Serialization;

namespace ThienPhucDental.Auditing.Dto
{
    public class MinioAuditLogDto
    {
        [JsonPropertyName("time")]
        public DateTime Time { get; set; }

        [JsonPropertyName("user")]
        public string User { get; set; } // Ai ghi?

        [JsonPropertyName("bucket")]
        public string Bucket { get; set; } // Tenant nào (hoặc bucket nào)?

        [JsonPropertyName("object")]
        public string Object { get; set; } // File nào?

        [JsonPropertyName("api")]
        public MinioApiInfo Api { get; set; } // Hành động gì?

        [JsonPropertyName("requestID")]
        public string RequestId { get; set; }

        [JsonPropertyName("requestSource")]
        public string RequestSource { get; set; }
    }

    public class MinioApiInfo
    {
        [JsonPropertyName("bucketName")]
        public string BucketName { get; set; }

        [JsonPropertyName("objectName")]
        public string ObjectName { get; set; }
    }

    public class MinioAuditLogSearchInput : PagedAndSortedResultRequestDto
    {
        public string Keyword { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public string BucketName { get; set; }
        public string Action { get; set; }
    }
}
