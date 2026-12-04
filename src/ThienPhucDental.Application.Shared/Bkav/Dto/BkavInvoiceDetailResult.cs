using System;
using System.Collections.Generic;
using System.Text;

namespace ThienPhucDental.Bkav.Dto
{
    public class BkavInvoiceDetailResult
    {
        public BkavInvoice Invoice { get; set; }
        public List<InvoiceDetailWs> ListInvoiceDetailsWS { get; set; }
        public long PartnerInvoiceID { get; set; }
        public string PartnerInvoiceStringID { get; set; }
        public bool IsOk { get; set; }
        public bool IsError { get; set; }
    }
}
