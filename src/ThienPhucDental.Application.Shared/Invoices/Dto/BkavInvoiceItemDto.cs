using Abp.Application.Services.Dto;
using System;
using System.Collections.Generic;
using System.Text;

namespace ThienPhucDental.Invoices.Dto
{
    /// <summary>
    /// DTO cho từng dòng hàng hóa/dịch vụ trong hóa đơn.
    /// </summary>
    public class BkavInvoiceItemDto : EntityDto<Guid>
    {
        public string ItemName { get; set; }
        public string UnitName { get; set; }
        public decimal Qty { get; set; }
        public decimal Price { get; set; }
        public decimal Amount { get; set; }
        public int TaxRateID { get; set; }
        public decimal TaxRate { get; set; }
        public decimal TaxAmount { get; set; }
        public bool IsDiscount { get; set; }
        public bool? IsIncrease { get; set; }
        public int ItemTypeID { get; set; }

        /// <summary>
        /// Liên kết tới dịch vụ nha khoa (nếu có).
        /// </summary>
        public Guid? DentalServiceId { get; set; }

        /// <summary>
        /// Tên dịch vụ nha khoa (nếu có).
        /// </summary>
        public string DentalServiceName { get; set; }
    }
}
