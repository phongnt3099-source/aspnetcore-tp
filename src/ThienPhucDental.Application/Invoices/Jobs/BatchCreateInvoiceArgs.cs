using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ThienPhucDental.Invoices.Dto;

namespace ThienPhucDental.Invoices.Jobs
{
    /// <summary>
    /// Args cho BatchCreateInvoiceJob.
    /// </summary>
    public class BatchCreateInvoiceArgs
    {
        public Guid BatchId { get; set; }
        public List<BkavCreateInvoiceInput> Invoices { get; set; }
        public int ChunkSize { get; set; } = 50;
        public long? CreatorUserId { get; set; }
        public int? TenantId { get; set; }

        public string CreatorUserName { get; set; }
    }
}
