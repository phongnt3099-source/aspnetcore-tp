using System;
using System.Collections.Generic;
using System.Text;

namespace ThienPhucDental.Invoices.Dto
{
    public class BatchCreateInvoiceRequest
    {
        public List<string> RecordIds { get; set; }
        public BatchInvoiceOptions Options { get; set; }
    }

    public class BatchInvoiceOptions
    {
        public DateTime? InvoiceDate { get; set; }

        /// <summary>
        /// Loại hóa đơn: 
        /// - "personal": Xuất cho chính bệnh nhân (Lấy thông tin từ hồ sơ)
        /// - "company": Xuất cho công ty (Yêu cầu nhập MST, Tên Cty, Địa chỉ)
        /// - "consumer": Bán cho người tiêu dùng (Khách lẻ - Không có thông tin)
        /// </summary>
        public string InvoiceType { get; set; }

        public int PayMethodID { get; set; } = 1;
        public int ReceiveTypeID { get; set; } = 1;

        public bool IsSendEmail { get; set; }
        public bool IsSendSms { get; set; }
        public string Note { get; set; }

        // Nếu InvoiceType = "company", bắt buộc phải có Tên Cty và MST áp dụng cho TOÀN BỘ danh sách
        public string CompanyUnitName { get; set; }
        public string CompanyTaxCode { get; set; }
        public string CompanyAddress { get; set; }
    }

    public class BatchCreateInvoiceResponse
    {
        public Guid BatchId { get; set; }
        public int TotalRecords { get; set; }
    }
}
