using Abp.Application.Services.Dto;
using System;
using System.Collections.Generic;
using System.Text;

namespace ThienPhucDental.Invoices.Dto
{
    /// <summary>
    /// Input để lấy danh sách hóa đơn (phân trang + filter).
    /// </summary>
    public class GetBkavInvoicesInput : PagedAndSortedResultRequestDto
    {
        /// <summary>
        /// Tìm theo tên người mua, mã HĐ, mã tra cứu.
        /// </summary>
        public string Filter { get; set; }

        /// <summary>
        /// Lọc theo trạng thái.
        /// </summary>
        public InvoiceStatus? Status { get; set; }

        /// <summary>
        /// Lọc theo khoảng ngày.
        /// </summary>
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }

        /// <summary>
        /// Lọc theo bệnh nhân.
        /// </summary>
        public Guid? PatientId { get; set; }

        /// <summary>
        /// Lọc theo mã số thuế người mua.
        /// </summary>
        public string BuyerTaxCode { get; set; }

        /// <summary>
        /// Lọc theo mẫu số hóa đơn.
        /// </summary>
        public string InvoiceForm { get; set; }

        /// <summary>
        /// Lọc theo ký hiệu hóa đơn.
        /// </summary>
        public string InvoiceSerial { get; set; }
    }
}
